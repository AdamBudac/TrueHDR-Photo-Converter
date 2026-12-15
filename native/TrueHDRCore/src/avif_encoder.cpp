#include "color_math.hpp"
#include "common.hpp"
#include "iso21496.hpp"

#include <avif/avif.h>

#include <algorithm>
#include <cmath>
#include <cstring>
#include <stdexcept>

namespace truehdr {

namespace {

struct AvifImageGuard {
    avifImage* img = nullptr;
    explicit AvifImageGuard(avifImage* i) : img(i) {}
    ~AvifImageGuard() {
        if (img) avifImageDestroy(img);
    }
};

struct AvifEncoderGuard {
    avifEncoder* enc = nullptr;
    explicit AvifEncoderGuard(avifEncoder* e) : enc(e) {}
    ~AvifEncoderGuard() {
        if (enc) avifEncoderDestroy(enc);
    }
};

void attach_avif_exif_xmp(avifImage* image, const ImageMetadata& meta) {
    if (!meta.exif.empty()) {
        (void)avifImageSetMetadataExif(image, meta.exif.data(), meta.exif.size());
    }
    if (!meta.xmp.empty()) {
        (void)avifImageSetMetadataXMP(image, meta.xmp.data(), meta.xmp.size());
    }
}

avifImage* make_sdr_avif_image_420(const ImageRGB8& sdr, bool include_icc) {
    avifImage* image = avifImageCreate(sdr.width, sdr.height, 8, AVIF_PIXEL_FORMAT_YUV420);
    if (!image) throw std::runtime_error("avifImageCreate (SDR) failed");

    image->yuvRange = AVIF_RANGE_FULL;
    image->colorPrimaries = AVIF_COLOR_PRIMARIES_BT709;
    image->transferCharacteristics = AVIF_TRANSFER_CHARACTERISTICS_SRGB;
    image->matrixCoefficients = AVIF_MATRIX_COEFFICIENTS_BT709;

    if (include_icc && !sdr.meta.icc.empty()) {
        (void)avifImageSetProfileICC(image, sdr.meta.icc.data(), sdr.meta.icc.size());
    }
    attach_avif_exif_xmp(image, sdr.meta);

    avifRGBImage rgb{};
    avifRGBImageSetDefaults(&rgb, image);
    rgb.format = AVIF_RGB_FORMAT_RGB;
    rgb.depth = 8;
    rgb.pixels = const_cast<uint8_t*>(sdr.pixels.data());
    rgb.rowBytes = sdr.width * 3;

    avifResult res = avifImageRGBToYUV(image, &rgb);
    if (res != AVIF_RESULT_OK) {
        avifImageDestroy(image);
        throw std::runtime_error(std::string("avifImageRGBToYUV (SDR) failed: ") + avifResultToString(res));
    }
    return image;
}

avifImage* make_hdr_pq_avif_image_420(const ImageRGB16& hdr) {
    avifImage* image = avifImageCreate(hdr.width, hdr.height, 10, AVIF_PIXEL_FORMAT_YUV420);
    if (!image) throw std::runtime_error("avifImageCreate (HDR PQ) failed");

    // Clean CICP 9/16/9 without conflicting PNG PQ ICC profile (AVIF v1.1 best practice)
    image->yuvRange = AVIF_RANGE_FULL;
    image->colorPrimaries = AVIF_COLOR_PRIMARIES_BT2020;
    image->transferCharacteristics = AVIF_TRANSFER_CHARACTERISTICS_SMPTE2084;
    image->matrixCoefficients = AVIF_MATRIX_COEFFICIENTS_BT2020_NCL;
    attach_avif_exif_xmp(image, hdr.meta);

    // Scale 16-bit [0..65535] -> 10-bit [0..1023] with exact rounding
    std::vector<uint16_t> rgb10(hdr.pixels.size());
    for (size_t i = 0; i < hdr.pixels.size(); ++i) {
        rgb10[i] = static_cast<uint16_t>((static_cast<uint32_t>(hdr.pixels[i]) * 1023u + 32767u) / 65535u);
    }

    avifRGBImage rgb{};
    avifRGBImageSetDefaults(&rgb, image);
    rgb.format = AVIF_RGB_FORMAT_RGB;
    rgb.depth = 10;
    rgb.pixels = reinterpret_cast<uint8_t*>(rgb10.data());
    rgb.rowBytes = hdr.width * 3 * sizeof(uint16_t);

    avifResult res = avifImageRGBToYUV(image, &rgb);
    if (res != AVIF_RESULT_OK) {
        avifImageDestroy(image);
        throw std::runtime_error(std::string("avifImageRGBToYUV (HDR PQ) failed: ") + avifResultToString(res));
    }
    return image;
}

void configure_avif_encoder(
    avifEncoder* enc,
    int quality,
    int gm_quality,
    uint32_t width,
    uint32_t height,
    uint32_t gm_width = 0,
    uint32_t gm_height = 0) {
    enc->codecChoice = AVIF_CODEC_CHOICE_AOM;
    enc->maxThreads = hardware_threads();
    enc->speed = 6;
    enc->quality = std::clamp(quality, 0, 100);
    enc->qualityAlpha = AVIF_QUALITY_LOSSLESS;
    enc->qualityGainMap = std::clamp(gm_quality, 0, 100);
    // 4x4 = 16 tiles for fast multi-threaded dav1d decoding (~80-120 ms on 6000x4000).
    // libavif applies the same tile log2 to the gain map; clamp to 2x2 if a downscaled gain map < 256 px.
    enc->autoTiling = AVIF_FALSE;
    int tile_cols = (width >= 512) ? 2 : 0;
    int tile_rows = (height >= 512) ? 2 : 0;
    if (gm_width > 0 && gm_width < 256) tile_cols = std::min(tile_cols, 1);
    if (gm_height > 0 && gm_height < 256) tile_rows = std::min(tile_rows, 1);
    enc->tileColsLog2 = tile_cols;
    enc->tileRowsLog2 = tile_rows;
}

void write_avif_to_file(avifEncoder* enc, const avifImage* image, const std::filesystem::path& out) {
    avifRWData raw = AVIF_DATA_EMPTY;
    avifResult res = avifEncoderWrite(enc, image, &raw);
    if (res != AVIF_RESULT_OK) {
        avifRWDataFree(&raw);
        std::string msg = std::string("avifEncoderWrite failed: ") + avifResultToString(res);
        if (enc->diag.error[0] != '\0') {
            msg += std::string(" (") + enc->diag.error + ")";
        }
        throw std::runtime_error(msg);
    }
    try {
        write_file_bytes(out, raw.data, raw.size);
    } catch (...) {
        avifRWDataFree(&raw);
        throw;
    }
    avifRWDataFree(&raw);
}

avifSignedFraction to_signed_frac(double v) {
    constexpr uint32_t kDen = 1000000u;
    return avifSignedFraction{static_cast<int32_t>(std::llround(v * kDen)), kDen};
}

avifUnsignedFraction to_unsigned_frac(double v) {
    constexpr uint32_t kDen = 1000000u;
    return avifUnsignedFraction{static_cast<uint32_t>(std::llround(std::max(0.0, v) * kDen)), kDen};
}

}  // namespace

void encode_sdr_avif_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality) {
    // Input PNG is already normalized to canonical sRGB in load_png_rgb8 -> emit clean colr(nclx) 1/13/1 only
    AvifImageGuard ig(make_sdr_avif_image_420(sdr, false));
    AvifEncoderGuard eg(avifEncoderCreate());
    if (!eg.enc) throw std::runtime_error("avifEncoderCreate failed");
    configure_avif_encoder(eg.enc, quality, quality, sdr.width, sdr.height);
    write_avif_to_file(eg.enc, ig.img, out);
}

void encode_hdr_pq_avif_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality) {
    AvifImageGuard ig(make_hdr_pq_avif_image_420(hdr));
    AvifEncoderGuard eg(avifEncoderCreate());
    if (!eg.enc) throw std::runtime_error("avifEncoderCreate failed");
    configure_avif_encoder(eg.enc, quality, quality, hdr.width, hdr.height);
    write_avif_to_file(eg.enc, ig.img, out);
}

// Native libavif 1.4.2 ISO 21496-1 Gain Map encoder directly from RAM:
//   - Strict 4:2:0 base AND strict 4:2:0 3-channel gain map (user requirement)
//   - 4x4 tiling (tileRowsLog2=2, tileColsLog2=2) for fast MT dav1d decoding
//   - Supports BOTH SDR-first (default, 8-bit sRGB base) AND HDR-first (Adobe 10-bit PQ base)
void encode_hdr_gm_avif_file(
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

    // Build base image (SDR-first -> 8-bit 4:2:0 sRGB 1/13/1; HDR-first -> 10-bit 4:2:0 PQ 9/16/9)
    const bool hdr_first = (direction == TRUEHDR_GM_HDR_FIRST);
    AvifImageGuard base_guard(
        hdr_first ? make_hdr_pq_avif_image_420(hdr) : make_sdr_avif_image_420(*sdr_src, false));

    // Compute shared ISO 21496-1 gain map (offset = 1/64, real peak headroom;
    // 1/2 linear resolution when quality < 100, full 1:1 resolution at quality == 100)
    const bool half_gm = (std::clamp(quality, 0, 100) < 100);
    const int gm_q = compute_gain_map_quality(quality);
    GainMapComputation gm = compute_iso21496_gain_map(hdr_lin_2020, *sdr_src, direction, half_gm);

    // Encode gain map pixels in strict 4:2:0 (8-bit, full range, unspecified primaries/transfer per libavif spec)
    avifImage* gm_img = avifImageCreate(gm.gain_map.width, gm.gain_map.height, 8, AVIF_PIXEL_FORMAT_YUV420);
    if (!gm_img) throw std::runtime_error("avifImageCreate (gain map) failed");
    gm_img->yuvRange = AVIF_RANGE_FULL;
    gm_img->colorPrimaries = AVIF_COLOR_PRIMARIES_UNSPECIFIED;
    gm_img->transferCharacteristics = AVIF_TRANSFER_CHARACTERISTICS_UNSPECIFIED;
    gm_img->matrixCoefficients = AVIF_MATRIX_COEFFICIENTS_BT709;

    avifRGBImage gm_rgb{};
    avifRGBImageSetDefaults(&gm_rgb, gm_img);
    gm_rgb.format = AVIF_RGB_FORMAT_RGB;
    gm_rgb.depth = 8;
    gm_rgb.pixels = gm.gain_map.pixels.data();
    gm_rgb.rowBytes = gm.gain_map.width * 3;
    avifResult conv = avifImageRGBToYUV(gm_img, &gm_rgb);
    if (conv != AVIF_RESULT_OK) {
        avifImageDestroy(gm_img);
        throw std::runtime_error(std::string("avifImageRGBToYUV (gain map) failed: ") + avifResultToString(conv));
    }

    avifGainMap* agm = avifGainMapCreate();
    if (!agm) {
        avifImageDestroy(gm_img);
        throw std::runtime_error("avifGainMapCreate failed");
    }
    agm->image = gm_img;  // ownership transferred to agm -> base_guard.img
    agm->useBaseColorSpace = gm.meta.use_base_color_space ? AVIF_TRUE : AVIF_FALSE;
    agm->baseHdrHeadroom = to_unsigned_frac(gm.meta.base_hdr_headroom_ev);
    agm->alternateHdrHeadroom = to_unsigned_frac(gm.meta.alternate_hdr_headroom_ev);
    for (int c = 0; c < 3; ++c) {
        agm->gainMapMin[c] = to_signed_frac(gm.meta.gain_map_min_ev[c]);
        agm->gainMapMax[c] = to_signed_frac(gm.meta.gain_map_max_ev[c]);
        agm->gainMapGamma[c] = to_unsigned_frac(gm.meta.gamma[c]);
        agm->baseOffset[c] = to_signed_frac(gm.meta.base_offset[c]);
        agm->alternateOffset[c] = to_signed_frac(gm.meta.alternate_offset[c]);
    }

    if (hdr_first) {
        // Base = 10-bit PQ Rec.2020, Alternate = 8-bit sRGB BT.709
        agm->altColorPrimaries = AVIF_COLOR_PRIMARIES_BT709;
        agm->altTransferCharacteristics = AVIF_TRANSFER_CHARACTERISTICS_SRGB;
        agm->altMatrixCoefficients = AVIF_MATRIX_COEFFICIENTS_BT709;
        agm->altYUVRange = AVIF_RANGE_FULL;
        agm->altDepth = 8;
        agm->altPlaneCount = 3;
    } else {
        // Base = 8-bit sRGB BT.709, Alternate = 10-bit PQ Rec.2020
        agm->altColorPrimaries = AVIF_COLOR_PRIMARIES_BT2020;
        agm->altTransferCharacteristics = AVIF_TRANSFER_CHARACTERISTICS_SMPTE2084;
        agm->altMatrixCoefficients = AVIF_MATRIX_COEFFICIENTS_BT2020_NCL;
        agm->altYUVRange = AVIF_RANGE_FULL;
        agm->altDepth = 10;
        agm->altPlaneCount = 3;
    }

    base_guard.img->gainMap = agm;

    AvifEncoderGuard eg(avifEncoderCreate());
    if (!eg.enc) throw std::runtime_error("avifEncoderCreate failed");
    configure_avif_encoder(
        eg.enc, quality, gm_q, hdr.width, hdr.height, gm.gain_map.width, gm.gain_map.height);
    write_avif_to_file(eg.enc, base_guard.img, out);
}

}  // namespace truehdr
