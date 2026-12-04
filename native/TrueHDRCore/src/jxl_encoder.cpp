#include "color_math.hpp"
#include "common.hpp"
#include "iso21496.hpp"

#include <jxl/encode.h>
#include <jxl/encode_cxx.h>
#include <jxl/thread_parallel_runner.h>
#include <jxl/thread_parallel_runner_cxx.h>

#include <algorithm>
#include <cstring>
#include <stdexcept>
#include <vector>

namespace truehdr {

namespace {

JxlColorEncoding make_jxl_srgb_encoding() {
    JxlColorEncoding ce{};
    ce.color_space = JXL_COLOR_SPACE_RGB;
    ce.white_point = JXL_WHITE_POINT_D65;
    ce.primaries = JXL_PRIMARIES_SRGB;
    ce.transfer_function = JXL_TRANSFER_FUNCTION_SRGB;
    ce.rendering_intent = JXL_RENDERING_INTENT_RELATIVE;
    return ce;
}

JxlColorEncoding make_jxl_rec2020_pq_encoding() {
    JxlColorEncoding ce{};
    ce.color_space = JXL_COLOR_SPACE_RGB;
    ce.white_point = JXL_WHITE_POINT_D65;
    ce.primaries = JXL_PRIMARIES_2100;
    ce.transfer_function = JXL_TRANSFER_FUNCTION_PQ;
    ce.rendering_intent = JXL_RENDERING_INTENT_RELATIVE;
    return ce;
}

JxlColorEncoding make_jxl_linear_untagged_encoding() {
    JxlColorEncoding ce{};
    ce.color_space = JXL_COLOR_SPACE_RGB;
    ce.white_point = JXL_WHITE_POINT_D65;
    ce.primaries = JXL_PRIMARIES_SRGB;
    ce.transfer_function = JXL_TRANSFER_FUNCTION_LINEAR;
    ce.rendering_intent = JXL_RENDERING_INTENT_RELATIVE;
    return ce;
}

void add_metadata_boxes(JxlEncoder* enc, const ImageMetadata& meta) {
    if (!meta.exif.empty()) {
        // JXL 'Exif' box begins with a 4-byte big-endian offset (0) before the TIFF header
        std::vector<uint8_t> exif_box(4 + meta.exif.size(), 0);
        std::memcpy(exif_box.data() + 4, meta.exif.data(), meta.exif.size());
        if (JxlEncoderAddBox(enc, "Exif", exif_box.data(), exif_box.size(), JXL_TRUE) != JXL_ENC_SUCCESS) {
            throw std::runtime_error("JxlEncoderAddBox(Exif) failed");
        }
    }
    if (!meta.xmp.empty()) {
        if (JxlEncoderAddBox(enc, "xml ", meta.xmp.data(), meta.xmp.size(), JXL_TRUE) != JXL_ENC_SUCCESS) {
            throw std::runtime_error("JxlEncoderAddBox(xml ) failed");
        }
    }
}

std::vector<uint8_t> encode_jxl_stream(
    uint32_t width,
    uint32_t height,
    bool is_16bit,
    const void* pixels,
    size_t pixels_bytes,
    const JxlColorEncoding& color_encoding,
    int quality,
    bool use_container,
    const ImageMetadata* meta_opt,
    const std::vector<uint8_t>* jhgm_box_opt) {
    auto runner = JxlThreadParallelRunnerMake(nullptr, static_cast<size_t>(hardware_threads()));
    auto enc = JxlEncoderMake(nullptr);
    if (!enc) throw std::runtime_error("JxlEncoderCreate failed");

    if (JxlEncoderSetParallelRunner(enc.get(), JxlThreadParallelRunner, runner.get()) != JXL_ENC_SUCCESS) {
        throw std::runtime_error("JxlEncoderSetParallelRunner failed");
    }

    const bool need_boxes =
        use_container ||
        (jhgm_box_opt && !jhgm_box_opt->empty()) ||
        (meta_opt && (!meta_opt->exif.empty() || !meta_opt->xmp.empty()));
    if (need_boxes) {
        if (JxlEncoderUseBoxes(enc.get()) != JXL_ENC_SUCCESS) {
            throw std::runtime_error("JxlEncoderUseBoxes failed");
        }
    }

    JxlBasicInfo basic{};
    JxlEncoderInitBasicInfo(&basic);
    basic.xsize = width;
    basic.ysize = height;
    basic.bits_per_sample = is_16bit ? 16 : 8;
    basic.num_color_channels = 3;
    basic.num_extra_channels = 0;
    basic.uses_original_profile = (quality >= 100) ? JXL_TRUE : JXL_FALSE;
    if (JxlEncoderSetBasicInfo(enc.get(), &basic) != JXL_ENC_SUCCESS) {
        throw std::runtime_error("JxlEncoderSetBasicInfo failed");
    }

    if (JxlEncoderSetColorEncoding(enc.get(), &color_encoding) != JXL_ENC_SUCCESS) {
        throw std::runtime_error("JxlEncoderSetColorEncoding failed");
    }

    JxlEncoderFrameSettings* frame = JxlEncoderFrameSettingsCreate(enc.get(), nullptr);
    const int q = std::clamp(quality, 0, 100);
    if (q >= 100) {
        JxlEncoderSetFrameLossless(frame, JXL_TRUE);
    } else {
        const float dist = JxlEncoderDistanceFromQuality(static_cast<float>(q));
        JxlEncoderSetFrameDistance(frame, dist);
        // Match cjxl reference settings: VarDCT (modular=0), gaborish=1
        JxlEncoderFrameSettingsSetOption(frame, JXL_ENC_FRAME_SETTING_MODULAR, 0);
        JxlEncoderFrameSettingsSetOption(frame, JXL_ENC_FRAME_SETTING_GABORISH, 1);
    }
    JxlEncoderFrameSettingsSetOption(frame, JXL_ENC_FRAME_SETTING_EFFORT, 7);
    JxlEncoderFrameSettingsSetOption(frame, JXL_ENC_FRAME_SETTING_BROTLI_EFFORT, 11);

    JxlPixelFormat fmt{};
    fmt.num_channels = 3;
    fmt.data_type = is_16bit ? JXL_TYPE_UINT16 : JXL_TYPE_UINT8;
    fmt.endianness = JXL_NATIVE_ENDIAN;
    fmt.align = 0;

    if (JxlEncoderAddImageFrame(frame, &fmt, pixels, pixels_bytes) != JXL_ENC_SUCCESS) {
        throw std::runtime_error("JxlEncoderAddImageFrame failed");
    }
    JxlEncoderCloseFrames(enc.get());

    if (need_boxes) {
        if (jhgm_box_opt && !jhgm_box_opt->empty()) {
            // ISO 21496-1 JXL Gain Map box ("jhgm") is stored uncompressed inside JXL container
            if (JxlEncoderAddBox(
                    enc.get(), "jhgm", jhgm_box_opt->data(), jhgm_box_opt->size(), JXL_FALSE) !=
                JXL_ENC_SUCCESS) {
                throw std::runtime_error("JxlEncoderAddBox(jhgm) failed");
            }
        }
        if (meta_opt) {
            add_metadata_boxes(enc.get(), *meta_opt);
        }
        JxlEncoderCloseBoxes(enc.get());
    }
    JxlEncoderCloseInput(enc.get());

    std::vector<uint8_t> compressed(65536);
    uint8_t* next_out = compressed.data();
    size_t avail_out = compressed.size();
    JxlEncoderStatus status = JXL_ENC_NEED_MORE_OUTPUT;
    while (status == JXL_ENC_NEED_MORE_OUTPUT) {
        status = JxlEncoderProcessOutput(enc.get(), &next_out, &avail_out);
        if (status == JXL_ENC_NEED_MORE_OUTPUT) {
            const size_t offset = static_cast<size_t>(next_out - compressed.data());
            compressed.resize(compressed.size() * 2);
            next_out = compressed.data() + offset;
            avail_out = compressed.size() - offset;
        }
    }
    if (status != JXL_ENC_SUCCESS) {
        throw std::runtime_error("JxlEncoderProcessOutput failed");
    }
    compressed.resize(static_cast<size_t>(next_out - compressed.data()));
    return compressed;
}

}  // namespace

void encode_sdr_jxl_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality) {
    auto bytes = encode_jxl_stream(
        sdr.width, sdr.height, false,
        sdr.pixels.data(), sdr.pixels.size(),
        make_jxl_srgb_encoding(), quality, false, &sdr.meta, nullptr);
    write_file_bytes(out, bytes);
}

void encode_hdr_pq_jxl_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality) {
    auto bytes = encode_jxl_stream(
        hdr.width, hdr.height, true,
        hdr.pixels.data(), hdr.pixels.size() * sizeof(uint16_t),
        make_jxl_rec2020_pq_encoding(), quality, false, &hdr.meta, nullptr);
    write_file_bytes(out, bytes);
}

// Native libjxl 0.13.0 ISO 21496-1 'jhgm' Gain Map encoder directly from RAM:
//   - Encodes gain map as a naked JXL codestream
//   - Serializes JxlGainMapBundle (ISO 21496-1 metadata + alternate color encoding + gain map)
//   - Embeds inside JXL container 'jhgm' box alongside SDR-first (8-bit sRGB base)
//     OR HDR-first (16-bit Rec.2020 PQ base) primary codestream!
void encode_hdr_gm_jxl_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_gm_direction_t direction) {
    const auto hdr_lin_2020 = pq16_to_linear_rec2020(hdr);

    ImageRGB8 auto_sdr;
    const ImageRGB8* sdr_src = nullptr;
    if (sdr_opt && sdr_opt->width == hdr.width && sdr_opt->height == hdr.height) {
        sdr_src = sdr_opt;
    } else {
        auto_sdr = tonemap_rec2020_linear_to_srgb8(hdr_lin_2020, hdr.width, hdr.height, hdr.meta);
        sdr_src = &auto_sdr;
    }

    const bool hdr_first = (direction == TRUEHDR_GM_HDR_FIRST);
    const GainMapComputation gm = compute_iso21496_gain_map(hdr_lin_2020, *sdr_src, direction);

    // 1. Encode gain map pixels as a naked JXL codestream (no container boxes)
    const std::vector<uint8_t> gm_codestream = encode_jxl_stream(
        gm.gain_map.width, gm.gain_map.height, false,
        gm.gain_map.pixels.data(), gm.gain_map.pixels.size(),
        make_jxl_linear_untagged_encoding(), quality, false, nullptr, nullptr);

    // 2. Serialize raw ISO 21496-1 GainMapMetadata (NO leading tmap version byte)
    const std::vector<uint8_t> iso_meta = serialize_iso21496_metadata(gm.meta, false);

    // 3. Serialize ISO 21496-1 JXL 'jhgm' box matching libjxl extras/gain_map.cc byte-for-byte:
    //    [u8 version=0][be16 meta_sz][meta][u8 ce_sz][jxl ColorEncoding][be32 alt_icc_sz=0][gm_codestream]
    //    Exact JXL ColorEncoding Bundle::Write bytes (ISO/IEC 18181-1 Table D.1, LSB-first):
    //      - sRGB D65 Relative (all_default=1):          {0x01}
    //      - Rec.2020 PQ D65 Relative (2100/PQ/D65/Rel): {0x90, 0x47, 0x0F}
    static constexpr uint8_t kJxlCeSrgb[] = {0x01};
    static constexpr uint8_t kJxlCeRec2020Pq[] = {0x90, 0x47, 0x0F};
    const uint8_t* ce_ptr = hdr_first ? kJxlCeSrgb : kJxlCeRec2020Pq;
    const uint8_t ce_sz = hdr_first ? static_cast<uint8_t>(sizeof(kJxlCeSrgb))
                                    : static_cast<uint8_t>(sizeof(kJxlCeRec2020Pq));

    std::vector<uint8_t> jhgm_bytes;
    jhgm_bytes.reserve(1 + 2 + iso_meta.size() + 1 + ce_sz + 4 + gm_codestream.size());
    jhgm_bytes.push_back(0);  // jhgm_version = 0
    const auto meta_sz = static_cast<uint16_t>(iso_meta.size());
    jhgm_bytes.push_back(static_cast<uint8_t>((meta_sz >> 8) & 0xFF));
    jhgm_bytes.push_back(static_cast<uint8_t>(meta_sz & 0xFF));
    jhgm_bytes.insert(jhgm_bytes.end(), iso_meta.begin(), iso_meta.end());
    jhgm_bytes.push_back(ce_sz);
    jhgm_bytes.insert(jhgm_bytes.end(), ce_ptr, ce_ptr + ce_sz);
    // alt_icc_size = 0 (4 big-endian bytes; color_encoding already identifies sRGB / Rec.2020 PQ)
    jhgm_bytes.push_back(0);
    jhgm_bytes.push_back(0);
    jhgm_bytes.push_back(0);
    jhgm_bytes.push_back(0);
    jhgm_bytes.insert(jhgm_bytes.end(), gm_codestream.begin(), gm_codestream.end());

    // 4. Encode primary JXL container with embedded 'jhgm' box (+ EXIF/XMP)
    std::vector<uint8_t> final_jxl;
    if (hdr_first) {
        final_jxl = encode_jxl_stream(
            hdr.width, hdr.height, true,
            hdr.pixels.data(), hdr.pixels.size() * sizeof(uint16_t),
            make_jxl_rec2020_pq_encoding(), quality, true, &hdr.meta, &jhgm_bytes);
    } else {
        final_jxl = encode_jxl_stream(
            sdr_src->width, sdr_src->height, false,
            sdr_src->pixels.data(), sdr_src->pixels.size(),
            make_jxl_srgb_encoding(), quality, true, &sdr_src->meta, &jhgm_bytes);
    }
    write_file_bytes(out, final_jxl);
}

}  // namespace truehdr
