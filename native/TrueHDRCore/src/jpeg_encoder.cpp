#include "color_math.hpp"
#include "common.hpp"
#include "iso21496.hpp"

#include <cstdio>
#include <jpeglib.h>
#include <jpegli/encode.h>
#include <ultrahdr_api.h>

#include <algorithm>
#include <cmath>
#include <cstring>
#include <stdexcept>
#include <vector>

namespace truehdr {

namespace {

struct JpegErrorMgr {
    jpeg_error_mgr pub;
};

[[noreturn]] void jpeg_error_exit_throw(j_common_ptr cinfo) {
    char msg[JMSG_LENGTH_MAX];
    (*cinfo->err->format_message)(cinfo, msg);
    throw std::runtime_error(std::string("libjpeg-turbo error: ") + msg);
}

[[noreturn]] void jpegli_error_exit_throw(j_common_ptr cinfo) {
    char msg[JMSG_LENGTH_MAX];
    (*cinfo->err->format_message)(cinfo, msg);
    throw std::runtime_error(std::string("jpegli error: ") + msg);
}

template <typename WriteMarkerFn>
void write_jpeg_icc(jpeg_compress_struct& cinfo, const std::vector<uint8_t>& icc, WriteMarkerFn write_marker) {
    if (icc.empty()) return;
    constexpr size_t kMaxChunk = 65533 - 14;  // 14-byte "ICC_PROFILE\0" + seq/total header
    const size_t total = (icc.size() + kMaxChunk - 1) / kMaxChunk;
    if (total > 255) return;

    std::vector<JOCTET> seg;
    for (size_t idx = 0; idx < total; ++idx) {
        const size_t off = idx * kMaxChunk;
        const size_t chunk = std::min(kMaxChunk, icc.size() - off);
        seg.resize(14 + chunk);
        std::memcpy(seg.data(), "ICC_PROFILE\0", 12);
        seg[12] = static_cast<JOCTET>(idx + 1);
        seg[13] = static_cast<JOCTET>(total);
        std::memcpy(seg.data() + 14, icc.data() + off, chunk);
        write_marker(&cinfo, JPEG_APP0 + 2, seg.data(), static_cast<unsigned int>(seg.size()));
    }
}

template <typename WriteMarkerFn>
void write_jpeg_exif(jpeg_compress_struct& cinfo, const std::vector<uint8_t>& exif, WriteMarkerFn write_marker) {
    if (exif.empty() || exif.size() + 6 > 65533) return;
    std::vector<JOCTET> seg(6 + exif.size());
    std::memcpy(seg.data(), "Exif\0\0", 6);
    std::memcpy(seg.data() + 6, exif.data(), exif.size());
    write_marker(&cinfo, JPEG_APP0 + 1, seg.data(), static_cast<unsigned int>(seg.size()));
}

template <typename WriteMarkerFn>
void write_jpeg_xmp(jpeg_compress_struct& cinfo, const std::vector<uint8_t>& xmp, WriteMarkerFn write_marker) {
    if (xmp.empty()) return;
    static constexpr char kNs[] = "http://ns.adobe.com/xap/1.0/";
    constexpr size_t kNsLen = sizeof(kNs);  // includes null terminator
    if (kNsLen + xmp.size() > 65533) return;
    std::vector<JOCTET> seg(kNsLen + xmp.size());
    std::memcpy(seg.data(), kNs, kNsLen);
    std::memcpy(seg.data() + kNsLen, xmp.data(), xmp.size());
    write_marker(&cinfo, JPEG_APP0 + 1, seg.data(), static_cast<unsigned int>(seg.size()));
}

std::vector<uint8_t> encode_jpeg_420_jpegli(
    const ImageRGB8& img,
    int quality,
    const std::vector<uint8_t>* override_icc,
    bool write_exif_xmp) {
    jpeg_compress_struct cinfo{};
    JpegErrorMgr jerr{};
    cinfo.err = jpegli_std_error(&jerr.pub);
    jerr.pub.error_exit = jpegli_error_exit_throw;
    jpegli_create_compress(&cinfo);

    unsigned char* out_buf = nullptr;
    unsigned long out_size = 0;

    struct CompressGuard {
        jpeg_compress_struct* c;
        unsigned char** buf;
        ~CompressGuard() {
            jpegli_destroy_compress(c);
            if (*buf) std::free(*buf);
        }
    } guard{&cinfo, &out_buf};

    jpegli_mem_dest(&cinfo, &out_buf, &out_size);
    cinfo.image_width = img.width;
    cinfo.image_height = img.height;
    cinfo.input_components = 3;
    cinfo.in_color_space = JCS_RGB;

    jpegli_set_cicp_transfer_function(&cinfo, 13);  // sRGB SDR transfer function
    jpegli_set_defaults(&cinfo);
    cinfo.write_JFIF_header = TRUE;
    // Strict 4:2:0 chroma subsampling + SOF0 Baseline + optimized Huffman (matches libjpeg-turbo profile)
    cinfo.comp_info[0].h_samp_factor = 2;
    cinfo.comp_info[0].v_samp_factor = 2;
    cinfo.comp_info[1].h_samp_factor = 1;
    cinfo.comp_info[1].v_samp_factor = 1;
    cinfo.comp_info[2].h_samp_factor = 1;
    cinfo.comp_info[2].v_samp_factor = 1;
    cinfo.optimize_coding = TRUE;
    jpegli_enable_adaptive_quantization(&cinfo, TRUE);
    jpegli_set_progressive_level(&cinfo, 0);  // Strict SOF0 Baseline sequential

    // 2-DQT jpegli_set_quality provides higher Cb/Cr PSNR & VMAF while keeping standard 2-table Baseline JPEG
    jpegli_set_quality(&cinfo, std::clamp(quality, 1, 100), TRUE);
    jpegli_start_compress(&cinfo, TRUE);

    auto wm = [](j_compress_ptr c, int m, const JOCTET* d, unsigned int l) {
        jpegli_write_marker(c, m, d, l);
    };
    if (write_exif_xmp) {
        write_jpeg_exif(cinfo, img.meta.exif, wm);
        write_jpeg_xmp(cinfo, img.meta.xmp, wm);
    }
    const std::vector<uint8_t>& icc = override_icc ? *override_icc : img.meta.icc;
    write_jpeg_icc(cinfo, icc, wm);

    const size_t stride = static_cast<size_t>(img.width) * 3;
    while (cinfo.next_scanline < cinfo.image_height) {
        JSAMPROW row = const_cast<JSAMPROW>(img.pixels.data() + cinfo.next_scanline * stride);
        jpegli_write_scanlines(&cinfo, &row, 1);
    }

    jpegli_finish_compress(&cinfo);
    return std::vector<uint8_t>(out_buf, out_buf + out_size);
}

}  // namespace

std::vector<uint8_t> encode_jpeg_420_bytes(
    const ImageRGB8& img,
    int quality,
    const std::vector<uint8_t>* override_icc,
    bool write_exif_xmp,
    truehdr_jpeg_encoder_t encoder) {
    if (encoder == TRUEHDR_JPEG_JPEGLI) {
        return encode_jpeg_420_jpegli(img, quality, override_icc, write_exif_xmp);
    }

    jpeg_compress_struct cinfo{};
    JpegErrorMgr jerr{};
    cinfo.err = jpeg_std_error(&jerr.pub);
    jerr.pub.error_exit = jpeg_error_exit_throw;
    jpeg_create_compress(&cinfo);

    unsigned char* out_buf = nullptr;
    unsigned long out_size = 0;

    struct CompressGuard {
        jpeg_compress_struct* c;
        unsigned char** buf;
        ~CompressGuard() {
            jpeg_destroy_compress(c);
            if (*buf) std::free(*buf);
        }
    } guard{&cinfo, &out_buf};

    jpeg_mem_dest(&cinfo, &out_buf, &out_size);
    cinfo.image_width = img.width;
    cinfo.image_height = img.height;
    cinfo.input_components = 3;
    cinfo.in_color_space = JCS_RGB;

    jpeg_set_defaults(&cinfo);
    // Strict 4:2:0 chroma subsampling (user requirement for file size + HW decode)
    cinfo.comp_info[0].h_samp_factor = 2;
    cinfo.comp_info[0].v_samp_factor = 2;
    cinfo.comp_info[1].h_samp_factor = 1;
    cinfo.comp_info[1].v_samp_factor = 1;
    cinfo.comp_info[2].h_samp_factor = 1;
    cinfo.comp_info[2].v_samp_factor = 1;
    cinfo.optimize_coding = TRUE;

    jpeg_set_quality(&cinfo, std::clamp(quality, 1, 100), TRUE);
    jpeg_start_compress(&cinfo, TRUE);

    auto wm = [](j_compress_ptr c, int m, const JOCTET* d, unsigned int l) {
        jpeg_write_marker(c, m, d, l);
    };
    if (write_exif_xmp) {
        write_jpeg_exif(cinfo, img.meta.exif, wm);
        write_jpeg_xmp(cinfo, img.meta.xmp, wm);
    }
    const std::vector<uint8_t>& icc = override_icc ? *override_icc : img.meta.icc;
    write_jpeg_icc(cinfo, icc, wm);

    const size_t stride = static_cast<size_t>(img.width) * 3;
    while (cinfo.next_scanline < cinfo.image_height) {
        JSAMPROW row = const_cast<JSAMPROW>(img.pixels.data() + cinfo.next_scanline * stride);
        jpeg_write_scanlines(&cinfo, &row, 1);
    }

    jpeg_finish_compress(&cinfo);
    return std::vector<uint8_t>(out_buf, out_buf + out_size);
}

ImageRGB8 decode_jpeg_rgb8(const uint8_t* data, size_t size) {
    jpeg_decompress_struct cinfo{};
    JpegErrorMgr jerr{};
    cinfo.err = jpeg_std_error(&jerr.pub);
    jerr.pub.error_exit = jpeg_error_exit_throw;
    jpeg_create_decompress(&cinfo);

    struct DecompressGuard {
        jpeg_decompress_struct* c;
        ~DecompressGuard() { jpeg_destroy_decompress(c); }
    } guard{&cinfo};

    jpeg_mem_src(&cinfo, data, static_cast<unsigned long>(size));
    jpeg_read_header(&cinfo, TRUE);
    cinfo.out_color_space = JCS_RGB;
    jpeg_start_decompress(&cinfo);

    ImageRGB8 out;
    out.width = cinfo.output_width;
    out.height = cinfo.output_height;
    out.pixels.resize(static_cast<size_t>(out.width) * out.height * 3);

    const size_t stride = static_cast<size_t>(out.width) * 3;
    while (cinfo.output_scanline < cinfo.output_height) {
        JSAMPROW row = out.pixels.data() + cinfo.output_scanline * stride;
        jpeg_read_scanlines(&cinfo, &row, 1);
    }
    jpeg_finish_decompress(&cinfo);
    return out;
}

void encode_sdr_jpeg_file(
    const ImageRGB8& sdr,
    const std::filesystem::path& out,
    int quality,
    truehdr_jpeg_encoder_t encoder) {
    auto bytes = encode_jpeg_420_bytes(sdr, quality, nullptr, true, encoder);
    write_file_bytes(out, bytes);
}

// Single-pass ISO 21496-1 Ultra HDR JPEG encoder (libultrahdr v2.0.2 Scenario 4):
//   - Strict 4:2:0 SDR base encoded ONCE via selected JPEG encoder (libjpeg-turbo or jpegli; preserves ICC + EXIF + XMP)
//   - Custom ISO 21496-1 Gain Map computed in Rec.2020 with offset = 1/64 & real peak headroom
//   - Strict 4:2:0 3-channel Gain Map JPEG encoded ONCE via selected JPEG encoder with Rec.2020 alternate ICC
//   - Zero double JPEG re-encoding, zero duplicate APP2 ISO 21496-1 markers
void encode_hdr_gm_jpeg_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_jpeg_encoder_t encoder) {
    const auto hdr_lin_2020 = pq16_to_linear_rec2020(hdr);

    ImageRGB8 auto_sdr;
    const ImageRGB8* base_src = nullptr;
    const std::vector<uint8_t>* base_icc_override = nullptr;

    if (sdr_opt && sdr_opt->width == hdr.width && sdr_opt->height == hdr.height) {
        base_src = sdr_opt;
        if (sdr_opt->meta.icc.empty()) {
            base_icc_override = &standard_srgb_icc();
        }
    } else {
        auto_sdr = tonemap_rec2020_linear_to_srgb8(hdr_lin_2020, hdr.width, hdr.height, hdr.meta);
        base_src = &auto_sdr;
        base_icc_override = &standard_srgb_icc();
    }

    // 1. Encode 4:2:0 SDR base ONCE (keeps EXIF + XMP + ICC)
    std::vector<uint8_t> base_420 =
        encode_jpeg_420_bytes(*base_src, quality, base_icc_override, true, encoder);

    // 2. Decode base_420 in RAM so the gain map compensates for JPEG + 4:2:0 loss
    ImageRGB8 sdr_decoded = decode_jpeg_rgb8(base_420.data(), base_420.size());

    // 3. Compute ISO 21496-1 Gain Map (offset = 1/64, real peak headroom, SDR-first;
    //    1/2 linear resolution when quality < 100, full 1:1 resolution at quality == 100)
    const bool half_gm = (std::clamp(quality, 0, 100) < 100);
    const int gm_q = compute_gain_map_quality(quality);
    GainMapComputation gm = compute_iso21496_gain_map(
        hdr_lin_2020, sdr_decoded, TRUEHDR_GM_SDR_FIRST, half_gm);

    // 4. Encode 3-channel Gain Map JPEG ONCE in strict 4:2:0 at gm_q with Rec.2020 alternate ICC
    std::vector<uint8_t> gm_420 =
        encode_jpeg_420_bytes(gm.gain_map, gm_q, &standard_rec2020_icc(), false, encoder);

    // 5. Pack via libultrahdr Scenario 4 (direct compressed base + compressed gain map)
    uhdr_codec_private_t* enc = uhdr_create_encoder();
    if (!enc) throw std::runtime_error("uhdr_create_encoder failed");

    struct UhdrGuard {
        uhdr_codec_private_t* e;
        ~UhdrGuard() { uhdr_release_encoder(e); }
    } uguard{enc};

    uhdr_compressed_image_t base_desc{};
    base_desc.data = base_420.data();
    base_desc.data_sz = base_420.size();
    base_desc.capacity = base_420.size();
    base_desc.cg = UHDR_CG_BT_709;
    base_desc.ct = UHDR_CT_SRGB;
    base_desc.range = UHDR_CR_FULL_RANGE;

    uhdr_compressed_image_t gm_desc{};
    gm_desc.data = gm_420.data();
    gm_desc.data_sz = gm_420.size();
    gm_desc.capacity = gm_420.size();
    gm_desc.cg = UHDR_CG_BT_2100;
    gm_desc.ct = UHDR_CT_UNSPECIFIED;
    gm_desc.range = UHDR_CR_FULL_RANGE;

    uhdr_gainmap_metadata_t umeta{};
    for (int c = 0; c < 3; ++c) {
        umeta.min_content_boost[c] = static_cast<float>(std::exp2(gm.meta.gain_map_min_ev[c]));
        umeta.max_content_boost[c] = static_cast<float>(std::exp2(gm.meta.gain_map_max_ev[c]));
        umeta.gamma[c] = static_cast<float>(gm.meta.gamma[c]);
        umeta.offset_sdr[c] = static_cast<float>(gm.meta.base_offset[c]);
        umeta.offset_hdr[c] = static_cast<float>(gm.meta.alternate_offset[c]);
    }
    umeta.hdr_capacity_min = 1.0f;
    umeta.hdr_capacity_max = gm.hdr_peak_linear;
    umeta.use_base_cg = 0;  // Rec.2020 alternate color space

    auto check = [](const uhdr_error_info_t& err, const char* step) {
        if (err.error_code != UHDR_CODEC_OK) {
            std::string msg = std::string("libultrahdr ") + step + " failed";
            if (err.has_detail) msg += std::string(": ") + err.detail;
            throw std::runtime_error(msg);
        }
    };

    check(uhdr_enc_set_compressed_image(enc, &base_desc, UHDR_BASE_IMG), "set_base");
    check(uhdr_enc_set_gainmap_image(enc, &gm_desc, &umeta), "set_gainmap");
    check(uhdr_encode(enc), "encode");

    uhdr_compressed_image_t* encoded = uhdr_get_encoded_stream(enc);
    if (!encoded || !encoded->data || encoded->data_sz == 0) {
        throw std::runtime_error("uhdr_get_encoded_stream returned empty stream");
    }

    write_file_bytes(out, static_cast<const uint8_t*>(encoded->data), encoded->data_sz);
}

}  // namespace truehdr
