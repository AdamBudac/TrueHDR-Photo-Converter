#include "common.hpp"

#include <png.h>

#include <cstdio>
#include <cstring>
#include <stdexcept>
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

void extract_png_metadata(png_structp png_ptr, png_infop info_ptr, ImageMetadata& meta) {
    // 1. iCCP embedded ICC profile
    png_charp name = nullptr;
    int comp_type = 0;
    png_bytep profile = nullptr;
    png_uint_32 proflen = 0;
    if (png_get_iCCP(png_ptr, info_ptr, &name, &comp_type, &profile, &proflen) == PNG_INFO_iCCP) {
        if (profile && proflen > 0) {
            meta.icc.assign(profile, profile + proflen);
        }
    }

    // 2. eXIf chunk (raw TIFF payload)
#ifdef PNG_eXIf_SUPPORTED
    png_uint_32 num_exif = 0;
    png_bytep exif_buf = nullptr;
    if (png_get_eXIf_1(png_ptr, info_ptr, &num_exif, &exif_buf) == PNG_INFO_eXIf) {
        if (exif_buf && num_exif > 0) {
            meta.exif.assign(exif_buf, exif_buf + num_exif);
        }
    }
#endif

    // 3. iTXt XMP packet ("XML:com.adobe.xmp")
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
