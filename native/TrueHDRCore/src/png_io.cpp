#include "color_math.hpp"
#include "common.hpp"

#include <lcms2.h>
#include <png.h>

#include <algorithm>
#include <cctype>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <initializer_list>
#include <stdexcept>
#include <string>
#include <vector>

namespace truehdr {

namespace {

void silent_png_warning(png_structp, png_const_charp) {
    // Intentionally suppress non-fatal iCCP warnings (e.g. "PCS illuminant is not D50")
}

void throw_png_error(png_structp, png_const_charp msg) {
    throw std::runtime_error(std::string("libpng error: ") + (msg ? msg : "unknown"));
}

FILE* open_file_utf8(const std::filesystem::path& path, const wchar_t* mode) {
#if defined(_WIN32)
    return _wfopen(path.c_str(), mode);
#else
    (void)mode;
    return std::fopen(path.c_str(), "rb");
#endif
}

struct FileGuard {
    FILE* fp = nullptr;
    explicit FileGuard(FILE* f) : fp(f) {}
    ~FileGuard() {
        if (fp) std::fclose(fp);
    }
};

struct CmsProfileGuard {
    cmsHPROFILE h = nullptr;
    explicit CmsProfileGuard(cmsHPROFILE p = nullptr) : h(p) {}
    ~CmsProfileGuard() {
        if (h) cmsCloseProfile(h);
    }
};

struct CmsTransformGuard {
    cmsHTRANSFORM t = nullptr;
    explicit CmsTransformGuard(cmsHTRANSFORM x = nullptr) : t(x) {}
    ~CmsTransformGuard() {
        if (t) cmsDeleteTransform(t);
    }
};

std::string to_upper_ascii(std::string s) {
    for (char& ch : s) {
        ch = static_cast<char>(std::toupper(static_cast<unsigned char>(ch)));
    }
    return s;
}

std::string read_icc_description_upper(cmsHPROFILE prof, const std::string& fallback_name) {
    std::string combined = fallback_name;
    if (prof) {
        char desc[256] = {};
        if (cmsGetProfileInfoASCII(prof, cmsInfoDescription, "en", "US", desc, sizeof(desc)) > 0) {
            if (!combined.empty()) combined.push_back(' ');
            combined += desc;
        }
    }
    return to_upper_ascii(std::move(combined));
}

bool contains_any(const std::string& hay, std::initializer_list<const char*> needles) {
    for (const char* n : needles) {
        if (hay.find(n) != std::string::npos) return true;
    }
    return false;
}

void convert_sdr8_primaries_to_srgb(ImageRGB8& img, uint8_t src_primaries) {
    const auto& srgb_lut = srgb_eotf_lut();
    const size_t npix = static_cast<size_t>(img.width) * img.height;
    for (size_t i = 0; i < npix; ++i) {
        const float r = srgb_lut[img.pixels[3 * i + 0]];
        const float g = srgb_lut[img.pixels[3 * i + 1]];
        const float b = srgb_lut[img.pixels[3 * i + 2]];
        float r7 = r, g7 = g, b7 = b;
        if (src_primaries == 12) {
            p3_to_rgb709(r, g, b, r7, g7, b7);
        } else if (src_primaries == 9) {
            rgb2020_to_rgb709(r, g, b, r7, g7, b7);
        }
        img.pixels[3 * i + 0] = linear_to_srgb8(r7);
        img.pixels[3 * i + 1] = linear_to_srgb8(g7);
        img.pixels[3 * i + 2] = linear_to_srgb8(b7);
    }
    img.meta.icc = standard_srgb_icc();
    img.meta.has_srgb_chunk = true;
    img.meta.has_cicp = true;
    img.meta.cicp_primaries = 1;
    img.meta.cicp_transfer = 13;
    img.meta.cicp_matrix = 0;
    img.meta.cicp_full_range = 1;
}

// Normalize non-sRGB SDR PNG inputs (Display P3, Adobe RGB, ProPhoto, etc.) into canonical 8-bit sRGB.
// Identity fast-path incurs 0% pixel overhead for standard sRGB and untagged PNGs.
void normalize_sdr_png_to_srgb(ImageRGB8& img) {
    if (img.pixels.empty() || img.width == 0 || img.height == 0) return;

    // 1. Authoritative PNG cICP chunk (PNG 3rd Edition)
    if (img.meta.has_cicp) {
        const uint8_t p = img.meta.cicp_primaries;
        const uint8_t t = img.meta.cicp_transfer;
        if (t == 16 || t == 18) {
            // HDR transfer function (PQ/HLG): never pass through lcms2 SDR PCS
            return;
        }
        if (p == 1 && (t == 13 || t == 1 || t == 6 || t == 2 || t == 0)) {
            return;  // Canonical sRGB / BT.709 fast-path
        }
        if ((p == 12 || p == 9) && (t == 13 || t == 1 || t == 6 || t == 2 || t == 0)) {
            convert_sdr8_primaries_to_srgb(img, p);
            return;
        }
    }

    // 2. Explicit PNG sRGB chunk -> identity fast-path
    if (img.meta.has_srgb_chunk) {
        return;
    }

    // 3. Embedded iCCP profile inspection & lcms2 16-bit transform
    if (!img.meta.icc.empty()) {
        CmsProfileGuard in_prof(cmsOpenProfileFromMem(
            img.meta.icc.data(), static_cast<cmsUInt32Number>(img.meta.icc.size())));
        if (!in_prof.h || cmsGetColorSpace(in_prof.h) != cmsSigRgbData) {
            return;
        }

        // Check ICC v4.4 cicp tag first
        const auto* icc_cicp = static_cast<const cmsVideoSignalType*>(
            cmsReadTag(in_prof.h, cmsSigcicpTag));
        if (icc_cicp) {
            const uint8_t p = icc_cicp->ColourPrimaries;
            const uint8_t t = icc_cicp->TransferCharacteristics;
            if (t == 16 || t == 18) {
                return;  // Never pass PQ/HLG through lcms2 PCS
            }
            if (p == 1 && (t == 13 || t == 1 || t == 6 || t == 2 || t == 0)) {
                return;  // Already sRGB fast-path
            }
            if ((p == 12 || p == 9) && (t == 13 || t == 1 || t == 6 || t == 2 || t == 0)) {
                convert_sdr8_primaries_to_srgb(img, p);
                return;
            }
        }

        // Guard against legacy HDR PQ/HLG ICC profiles lacking a cicp tag
        const std::string desc = read_icc_description_upper(in_prof.h, img.meta.icc_name);
        if (contains_any(desc, {"PQ", "2084", "PEQ", "HLG", "STD-B67"})) {
            return;
        }

        CmsProfileGuard srgb_prof(cmsCreate_sRGBProfile());
        if (!srgb_prof.h) return;

        CmsTransformGuard xform(cmsCreateTransform(
            in_prof.h, TYPE_RGB_16,
            srgb_prof.h, TYPE_RGB_16,
            INTENT_RELATIVE_COLORIMETRIC,
            cmsFLAGS_BLACKPOINTCOMPENSATION));
        if (!xform.t) return;

        // Fast identity check (< 0.05 ms): probe 6 mid-saturated + neutral RGB triplets.
        // Mid-saturated primaries catch Display P3, Adobe RGB, and ProPhoto without clipping,
        // while neutrals catch gamma differences (1.0 / 1.8 / 2.2 / 2.4).
        static constexpr uint8_t kProbes[6][3] = {
            {200, 100, 100},
            {100, 200, 100},
            {100, 100, 200},
            {64, 64, 64},
            {128, 128, 128},
            {192, 192, 192},
        };
        uint16_t probe_in[18];
        uint16_t probe_out[18];
        for (int i = 0; i < 6; ++i) {
            probe_in[3 * i + 0] = static_cast<uint16_t>(kProbes[i][0] * 257u);
            probe_in[3 * i + 1] = static_cast<uint16_t>(kProbes[i][1] * 257u);
            probe_in[3 * i + 2] = static_cast<uint16_t>(kProbes[i][2] * 257u);
        }
        cmsDoTransform(xform.t, probe_in, probe_out, 6);
        bool is_identity_srgb = true;
        for (int i = 0; i < 6 && is_identity_srgb; ++i) {
            for (int c = 0; c < 3; ++c) {
                const int out8 = static_cast<int>((static_cast<uint32_t>(probe_out[3 * i + c]) * 255u + 32767u) / 65535u);
                if (std::abs(out8 - static_cast<int>(kProbes[i][c])) > 1) {
                    is_identity_srgb = false;
                    break;
                }
            }
        }
        if (is_identity_srgb) {
            return;  // 0% pixel overhead for standard sRGB ICC profiles
        }

        // Convert row-by-row via 16-bit intermediate (zero 8-bit banding, tiny L1-hot buffer)
        const size_t row_samples = static_cast<size_t>(img.width) * 3;
        std::vector<uint16_t> row16(row_samples);
        for (uint32_t y = 0; y < img.height; ++y) {
            uint8_t* row8 = img.pixels.data() + static_cast<size_t>(y) * row_samples;
            for (size_t k = 0; k < row_samples; ++k) {
                row16[k] = static_cast<uint16_t>(row8[k] * 257u);
            }
            cmsDoTransform(xform.t, row16.data(), row16.data(), img.width);
            for (size_t k = 0; k < row_samples; ++k) {
                row8[k] = static_cast<uint8_t>((static_cast<uint32_t>(row16[k]) * 255u + 32767u) / 65535u);
            }
        }

        img.meta.icc = standard_srgb_icc();
        img.meta.has_srgb_chunk = true;
        img.meta.has_cicp = true;
        img.meta.cicp_primaries = 1;
        img.meta.cicp_transfer = 13;
        img.meta.cicp_matrix = 0;
        img.meta.cicp_full_range = 1;
        return;
    }

    // 4. Fallback: explicit Display P3 cHRM chunk with no cICP/sRGB/iCCP
    if (img.meta.has_chrm) {
        const bool is_p3_chrm =
            std::abs(img.meta.chrm_rx - 0.680) < 0.005 &&
            std::abs(img.meta.chrm_ry - 0.320) < 0.005 &&
            std::abs(img.meta.chrm_gx - 0.265) < 0.005 &&
            std::abs(img.meta.chrm_gy - 0.690) < 0.005;
        if (is_p3_chrm) {
            convert_sdr8_primaries_to_srgb(img, 12);
        }
    }
}

// Normalize non-Rec.2020-PQ HDR PNG inputs (Display P3 PQ, BT.709 PQ, or HLG in Rec.2020/P3/709)
// analytically into canonical 16-bit Rec.2020 PQ. Zero overhead for standard Rec.2020 PQ or untagged PNGs.
void normalize_hdr_png_to_rec2020_pq(ImageRGB16& img) {
    if (img.pixels.empty() || img.width == 0 || img.height == 0) return;

    uint8_t primaries = 2;  // 2 = unspecified
    uint8_t transfer = 2;

    // 1. Authoritative PNG cICP chunk
    if (img.meta.has_cicp) {
        primaries = img.meta.cicp_primaries;
        transfer = img.meta.cicp_transfer;
    } else if (!img.meta.icc.empty()) {
        // 2. Embedded iCCP v4.4 cicp tag + profile description fallback
        CmsProfileGuard in_prof(cmsOpenProfileFromMem(
            img.meta.icc.data(), static_cast<cmsUInt32Number>(img.meta.icc.size())));
        if (in_prof.h) {
            const auto* icc_cicp = static_cast<const cmsVideoSignalType*>(
                cmsReadTag(in_prof.h, cmsSigcicpTag));
            if (icc_cicp) {
                primaries = icc_cicp->ColourPrimaries;
                transfer = icc_cicp->TransferCharacteristics;
            }
        }
        if (primaries == 2 || transfer == 2) {
            const std::string desc = read_icc_description_upper(in_prof.h, img.meta.icc_name);
            if (transfer == 2) {
                if (contains_any(desc, {"HLG", "STD-B67", "ARIB"})) {
                    transfer = 18;
                } else if (contains_any(desc, {"PQ", "2084", "PEQ"})) {
                    transfer = 16;
                }
            }
            if (primaries == 2) {
                if (contains_any(desc, {"2020", "2100", "202_"})) {
                    primaries = 9;
                } else if (contains_any(desc, {"P3", "DCI"})) {
                    primaries = 12;
                } else if (contains_any(desc, {"709", "SRGB"})) {
                    primaries = 1;
                }
            }
        }
    }

    // Identity fast-path (0% overhead): canonical Rec.2020 PQ or untagged HDR PNG
    const bool is_canonical_primaries = (primaries == 9 || primaries == 2 || primaries == 0);
    const bool is_canonical_transfer = (transfer == 16 || transfer == 2 || transfer == 0);
    if (is_canonical_primaries && is_canonical_transfer) {
        return;
    }

    // Analytical normalization for HLG (transfer 18) or non-Rec.2020 PQ (Display P3 12 / BT.709 1,
    // including HDR PNGs with unspecified transfer 2/0 tagged via cLLI/mDCV or _HDR filename)
    if (transfer == 18 || ((transfer == 16 || transfer == 2 || transfer == 0) && (primaries == 12 || primaries == 1))) {
        const uint8_t eff_primaries = (primaries == 12 || primaries == 1) ? primaries : 9;
        const uint8_t eff_transfer = (transfer == 18) ? 18 : 16;
        normalize_hdr16_to_rec2020_pq(img.pixels, eff_primaries, eff_transfer);
        img.meta.icc.clear();
        img.meta.has_cicp = true;
        img.meta.cicp_primaries = 9;
        img.meta.cicp_transfer = 16;
        img.meta.cicp_matrix = 0;
        img.meta.cicp_full_range = 1;
    }
}

void extract_png_metadata(png_structp png_ptr, png_infop info_ptr, ImageMetadata& meta) {
    // 1. cICP chunk (PNG 3rd Edition, authoritative color space)
#ifdef PNG_cICP_SUPPORTED
    png_byte cp = 2, tc = 2, mc = 0, fr = 1;
    if (png_get_cICP(png_ptr, info_ptr, &cp, &tc, &mc, &fr) == PNG_INFO_cICP) {
        meta.has_cicp = true;
        meta.cicp_primaries = cp;
        meta.cicp_transfer = tc;
        meta.cicp_matrix = mc;
        meta.cicp_full_range = fr;
    }
#endif

    // 2. sRGB chunk
#ifdef PNG_sRGB_SUPPORTED
    int srgb_intent = 0;
    if (png_get_sRGB(png_ptr, info_ptr, &srgb_intent) == PNG_INFO_sRGB) {
        meta.has_srgb_chunk = true;
    }
#endif

    // 3. gAMA & cHRM chunks
#ifdef PNG_gAMA_SUPPORTED
    double gama = 0.0;
    if (png_get_gAMA(png_ptr, info_ptr, &gama) == PNG_INFO_gAMA) {
        meta.has_gama = true;
        meta.file_gamma = gama;
    }
#endif

#ifdef PNG_cHRM_SUPPORTED
    double wx = 0.0, wy = 0.0, rx = 0.0, ry = 0.0, gx = 0.0, gy = 0.0, bx = 0.0, by = 0.0;
    if (png_get_cHRM(png_ptr, info_ptr, &wx, &wy, &rx, &ry, &gx, &gy, &bx, &by) == PNG_INFO_cHRM) {
        meta.has_chrm = true;
        meta.chrm_wx = wx; meta.chrm_wy = wy;
        meta.chrm_rx = rx; meta.chrm_ry = ry;
        meta.chrm_gx = gx; meta.chrm_gy = gy;
        meta.chrm_bx = bx; meta.chrm_by = by;
    }
#endif

    // 4. iCCP embedded ICC profile
    png_charp name = nullptr;
    int comp_type = 0;
    png_bytep profile = nullptr;
    png_uint_32 proflen = 0;
    if (png_get_iCCP(png_ptr, info_ptr, &name, &comp_type, &profile, &proflen) == PNG_INFO_iCCP) {
        if (name) {
            meta.icc_name = name;
        }
        if (profile && proflen > 0) {
            meta.icc.assign(profile, profile + proflen);
        }
    }

    // 5. eXIf chunk (raw TIFF payload)
#ifdef PNG_eXIf_SUPPORTED
    png_uint_32 num_exif = 0;
    png_bytep exif_buf = nullptr;
    if (png_get_eXIf_1(png_ptr, info_ptr, &num_exif, &exif_buf) == PNG_INFO_eXIf) {
        if (exif_buf && num_exif > 0) {
            meta.exif.assign(exif_buf, exif_buf + num_exif);
        }
    }
#endif

    // 6. iTXt XMP packet ("XML:com.adobe.xmp")
    png_textp text_ptr = nullptr;
    int num_text = 0;
    if (png_get_text(png_ptr, info_ptr, &text_ptr, &num_text) > 0 && text_ptr) {
        for (int i = 0; i < num_text; ++i) {
            if (text_ptr[i].key && std::strcmp(text_ptr[i].key, "XML:com.adobe.xmp") == 0) {
                const char* txt = text_ptr[i].text;
                size_t len = text_ptr[i].itxt_length > 0
                                 ? text_ptr[i].itxt_length
                                 : (text_ptr[i].text_length > 0 ? text_ptr[i].text_length
                                                                : (txt ? std::strlen(txt) : 0));
                if (txt && len > 0) {
                    meta.xmp.assign(
                        reinterpret_cast<const uint8_t*>(txt),
                        reinterpret_cast<const uint8_t*>(txt) + len);
                    break;
                }
            }
        }
    }
}

}  // namespace

ImageRGB8 load_png_rgb8(const std::filesystem::path& path) {
    FileGuard fg(open_file_utf8(path, L"rb"));
    if (!fg.fp) {
        throw std::runtime_error("Cannot open PNG file: " + path.string());
    }

    png_structp png_ptr = png_create_read_struct(
        PNG_LIBPNG_VER_STRING, nullptr, throw_png_error, silent_png_warning);
    if (!png_ptr) throw std::runtime_error("png_create_read_struct failed");

    png_infop info_ptr = png_create_info_struct(png_ptr);
    if (!info_ptr) {
        png_destroy_read_struct(&png_ptr, nullptr, nullptr);
        throw std::runtime_error("png_create_info_struct failed");
    }

    struct PngGuard {
        png_structp p;
        png_infop i;
        ~PngGuard() { png_destroy_read_struct(&p, &i, nullptr); }
    } pg{png_ptr, info_ptr};

    png_init_io(png_ptr, fg.fp);
    png_read_info(png_ptr, info_ptr);

    const png_uint_32 width = png_get_image_width(png_ptr, info_ptr);
    const png_uint_32 height = png_get_image_height(png_ptr, info_ptr);
    const int color_type = png_get_color_type(png_ptr, info_ptr);
    const int bit_depth = png_get_bit_depth(png_ptr, info_ptr);

    ImageRGB8 out;
    out.width = width;
    out.height = height;
    extract_png_metadata(png_ptr, info_ptr, out.meta);

    if (bit_depth == 16) png_set_scale_16(png_ptr);
    if (color_type == PNG_COLOR_TYPE_PALETTE) png_set_palette_to_rgb(png_ptr);
    if (color_type == PNG_COLOR_TYPE_GRAY && bit_depth < 8) png_set_expand_gray_1_2_4_to_8(png_ptr);
    if (color_type == PNG_COLOR_TYPE_GRAY || color_type == PNG_COLOR_TYPE_GRAY_ALPHA) {
        png_set_gray_to_rgb(png_ptr);
    }
    if (color_type & PNG_COLOR_MASK_ALPHA) png_set_strip_alpha(png_ptr);
    if (png_get_valid(png_ptr, info_ptr, PNG_INFO_tRNS)) png_set_strip_alpha(png_ptr);

    png_read_update_info(png_ptr, info_ptr);

    out.pixels.resize(static_cast<size_t>(width) * height * 3);
    std::vector<png_bytep> rows(height);
    for (png_uint_32 y = 0; y < height; ++y) {
        rows[y] = out.pixels.data() + static_cast<size_t>(y) * width * 3;
    }
    png_read_image(png_ptr, rows.data());
    png_read_end(png_ptr, info_ptr);

    // Some writers place eXIf/iTXt after IDAT; re-extract if missing before IDAT
    if (out.meta.exif.empty() || out.meta.xmp.empty()) {
        ImageMetadata post;
        extract_png_metadata(png_ptr, info_ptr, post);
        if (out.meta.exif.empty()) out.meta.exif = std::move(post.exif);
        if (out.meta.xmp.empty()) out.meta.xmp = std::move(post.xmp);
    }

    normalize_sdr_png_to_srgb(out);
    return out;
}

ImageRGB16 load_png_rgb16(const std::filesystem::path& path) {
    FileGuard fg(open_file_utf8(path, L"rb"));
    if (!fg.fp) {
        throw std::runtime_error("Cannot open HDR PNG file: " + path.string());
    }

    png_structp png_ptr = png_create_read_struct(
        PNG_LIBPNG_VER_STRING, nullptr, throw_png_error, silent_png_warning);
    if (!png_ptr) throw std::runtime_error("png_create_read_struct failed");

    png_infop info_ptr = png_create_info_struct(png_ptr);
    if (!info_ptr) {
        png_destroy_read_struct(&png_ptr, nullptr, nullptr);
        throw std::runtime_error("png_create_info_struct failed");
    }

    struct PngGuard {
        png_structp p;
        png_infop i;
        ~PngGuard() { png_destroy_read_struct(&p, &i, nullptr); }
    } pg{png_ptr, info_ptr};

    png_init_io(png_ptr, fg.fp);
    png_read_info(png_ptr, info_ptr);

    const png_uint_32 width = png_get_image_width(png_ptr, info_ptr);
    const png_uint_32 height = png_get_image_height(png_ptr, info_ptr);
    const int color_type = png_get_color_type(png_ptr, info_ptr);
    const int bit_depth = png_get_bit_depth(png_ptr, info_ptr);

    ImageRGB16 out;
    out.width = width;
    out.height = height;
    extract_png_metadata(png_ptr, info_ptr, out.meta);

    if (color_type == PNG_COLOR_TYPE_PALETTE) png_set_palette_to_rgb(png_ptr);
    if (color_type == PNG_COLOR_TYPE_GRAY && bit_depth < 8) png_set_expand_gray_1_2_4_to_8(png_ptr);
    if (color_type == PNG_COLOR_TYPE_GRAY || color_type == PNG_COLOR_TYPE_GRAY_ALPHA) {
        png_set_gray_to_rgb(png_ptr);
    }
    if (color_type & PNG_COLOR_MASK_ALPHA) png_set_strip_alpha(png_ptr);
    if (png_get_valid(png_ptr, info_ptr, PNG_INFO_tRNS)) png_set_strip_alpha(png_ptr);

    if (bit_depth < 16) {
        png_set_expand_16(png_ptr);
    }
    // PNG stores 16-bit samples big-endian; swap to native little-endian x86_64
    png_set_swap(png_ptr);

    png_read_update_info(png_ptr, info_ptr);

    out.pixels.resize(static_cast<size_t>(width) * height * 3);
    std::vector<png_bytep> rows(height);
    for (png_uint_32 y = 0; y < height; ++y) {
        rows[y] = reinterpret_cast<png_bytep>(
            out.pixels.data() + static_cast<size_t>(y) * width * 3);
    }
    png_read_image(png_ptr, rows.data());
    png_read_end(png_ptr, info_ptr);

    if (out.meta.exif.empty() || out.meta.xmp.empty()) {
        ImageMetadata post;
        extract_png_metadata(png_ptr, info_ptr, post);
        if (out.meta.exif.empty()) out.meta.exif = std::move(post.exif);
        if (out.meta.xmp.empty()) out.meta.xmp = std::move(post.xmp);
    }

    normalize_hdr_png_to_rec2020_pq(out);
    return out;
}

void save_png_rgb8(
    const std::filesystem::path& path,
    uint32_t width,
    uint32_t height,
    const uint8_t* rgb) {
    if (path.has_parent_path()) std::filesystem::create_directories(path.parent_path());
    FileGuard fg(open_file_utf8(path, L"wb"));
    if (!fg.fp) throw std::runtime_error("Cannot create PNG file: " + path.string());

    png_structp png_ptr = png_create_write_struct(
        PNG_LIBPNG_VER_STRING, nullptr, throw_png_error, silent_png_warning);
    png_infop info_ptr = png_create_info_struct(png_ptr);
    struct Guard {
        png_structp p;
        png_infop i;
        ~Guard() { png_destroy_write_struct(&p, &i); }
    } g{png_ptr, info_ptr};

    png_init_io(png_ptr, fg.fp);
    png_set_IHDR(
        png_ptr, info_ptr, width, height, 8, PNG_COLOR_TYPE_RGB,
        PNG_INTERLACE_NONE, PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
    png_write_info(png_ptr, info_ptr);

    std::vector<png_bytep> rows(height);
    for (uint32_t y = 0; y < height; ++y) {
        rows[y] = const_cast<png_bytep>(rgb + static_cast<size_t>(y) * width * 3);
    }
    png_write_image(png_ptr, rows.data());
    png_write_end(png_ptr, nullptr);
}

void save_png_rgb16(
    const std::filesystem::path& path,
    uint32_t width,
    uint32_t height,
    const uint16_t* rgb) {
    if (path.has_parent_path()) std::filesystem::create_directories(path.parent_path());
    FileGuard fg(open_file_utf8(path, L"wb"));
    if (!fg.fp) throw std::runtime_error("Cannot create HDR PNG file: " + path.string());

    png_structp png_ptr = png_create_write_struct(
        PNG_LIBPNG_VER_STRING, nullptr, throw_png_error, silent_png_warning);
    png_infop info_ptr = png_create_info_struct(png_ptr);
    struct Guard {
        png_structp p;
        png_infop i;
        ~Guard() { png_destroy_write_struct(&p, &i); }
    } g{png_ptr, info_ptr};

    png_init_io(png_ptr, fg.fp);
    png_set_IHDR(
        png_ptr, info_ptr, width, height, 16, PNG_COLOR_TYPE_RGB,
        PNG_INTERLACE_NONE, PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
    png_write_info(png_ptr, info_ptr);
    png_set_swap(png_ptr);  // native LE -> big-endian PNG

    std::vector<png_bytep> rows(height);
    for (uint32_t y = 0; y < height; ++y) {
        rows[y] = reinterpret_cast<png_bytep>(
            const_cast<uint16_t*>(rgb + static_cast<size_t>(y) * width * 3));
    }
    png_write_image(png_ptr, rows.data());
    png_write_end(png_ptr, nullptr);
}

}  // namespace truehdr
