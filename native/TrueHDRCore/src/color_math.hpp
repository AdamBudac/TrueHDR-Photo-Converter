#pragma once

#include "common.hpp"

#ifndef TRUEHDR_NO_LCMS2
#include <lcms2.h>
#endif

#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <vector>

namespace truehdr {

inline constexpr float kSdrWhiteNits = 203.0f;  // ITU-R BT.2408 diffuse SDR white
inline constexpr float kPqMaxNits = 10000.0f;   // SMPTE ST 2084 ceiling

// Cached 65536-entry SMPTE ST 2084 PQ -> linear light LUT normalized so 1.0 == 203 nits.
inline const std::array<float, 65536>& pq_eotf_lut() {
    static const std::array<float, 65536> lut = [] {
        std::array<float, 65536> t{};
        constexpr double m1 = 2610.0 / 16384.0;
        constexpr double m2 = 2523.0 / 4096.0 * 128.0;
        constexpr double c1 = 3424.0 / 4096.0;
        constexpr double c2 = 2413.0 / 4096.0 * 32.0;
        constexpr double c3 = 2392.0 / 4096.0 * 32.0;
        constexpr double scale = static_cast<double>(kPqMaxNits) / static_cast<double>(kSdrWhiteNits);
        for (uint32_t i = 0; i < 65536; ++i) {
            double v = static_cast<double>(i) / 65535.0;
            double p = std::pow(v, 1.0 / m2);
            double num = std::max(0.0, p - c1);
            double den = std::max(1e-12, c2 - c3 * p);
            double lin01 = std::pow(num / den, 1.0 / m1);
            t[i] = static_cast<float>(lin01 * scale);
        }
        return t;
    }();
    return lut;
}

inline uint16_t linear_to_pq16(float lin_203) {
    constexpr double m1 = 2610.0 / 16384.0;
    constexpr double m2 = 2523.0 / 4096.0 * 128.0;
    constexpr double c1 = 3424.0 / 4096.0;
    constexpr double c2 = 2413.0 / 4096.0 * 32.0;
    constexpr double c3 = 2392.0 / 4096.0 * 32.0;
    const double y = std::clamp(
        static_cast<double>(lin_203) * (static_cast<double>(kSdrWhiteNits) / static_cast<double>(kPqMaxNits)),
        0.0, 1.0);
    if (y <= 0.0) return 0u;
    const double ym1 = std::pow(y, m1);
    const double pq = std::pow((c1 + c2 * ym1) / (1.0 + c3 * ym1), m2);
    return static_cast<uint16_t>(std::lround(std::clamp(pq, 0.0, 1.0) * 65535.0));
}

// Cached 65536-entry ITU-R BT.2100 HLG inverse OETF LUT: signal E' [0..65535] -> scene linear E [0, 1].
inline const std::array<float, 65536>& hlg_inv_oetf_lut() {
    static const std::array<float, 65536> lut = [] {
        std::array<float, 65536> t{};
        constexpr double a = 0.17883277;
        constexpr double b = 1.0 - 4.0 * a;            // 0.28466892
        constexpr double c = 0.55991072952956202;      // 0.5 - a * ln(4 * a)
        for (uint32_t i = 0; i < 65536; ++i) {
            const double ep = static_cast<double>(i) / 65535.0;
            double lin = 0.0;
            if (ep <= 0.5) {
                lin = (ep * ep) / 3.0;
            } else {
                lin = (std::exp((ep - c) / a) + b) / 12.0;
            }
            t[i] = static_cast<float>(std::clamp(lin, 0.0, 1.0));
        }
        return t;
    }();
    return lut;
}

// Cached 256-entry IEC 61966-2-1 sRGB -> linear [0, 1] LUT.
inline const std::array<float, 256>& srgb_eotf_lut() {
    static const std::array<float, 256> lut = [] {
        std::array<float, 256> t{};
        for (int i = 0; i < 256; ++i) {
            double x = static_cast<double>(i) / 255.0;
            double lin = (x <= 0.04045) ? (x / 12.92) : std::pow((x + 0.055) / 1.055, 2.4);
            t[i] = static_cast<float>(lin);
        }
        return t;
    }();
    return lut;
}

inline uint8_t linear_to_srgb8(float lin) {
    float c = std::clamp(lin, 0.0f, 1.0f);
    float s = (c <= 0.0031308f) ? (12.92f * c) : (1.055f * std::pow(c, 1.0f / 2.4f) - 0.055f);
    return static_cast<uint8_t>(std::lround(std::clamp(s, 0.0f, 1.0f) * 255.0f));
}

// ITU-R BT.2087 exact linear BT.709 (sRGB) -> linear Rec.2020 3x3 matrix
inline void rgb709_to_rgb2020(float r7, float g7, float b7, float& r2, float& g2, float& b2) {
    r2 = std::max(0.0f, 0.6274039f * r7 + 0.3292830f * g7 + 0.0433131f * b7);
    g2 = std::max(0.0f, 0.0690973f * r7 + 0.9195404f * g7 + 0.0113623f * b7);
    b2 = std::max(0.0f, 0.0163914f * r7 + 0.0880133f * g7 + 0.8955953f * b7);
}

// ITU-R BT.2087 exact linear Rec.2020 -> linear BT.709 (sRGB) 3x3 matrix
inline void rgb2020_to_rgb709(float r2, float g2, float b2, float& r7, float& g7, float& b7) {
    r7 = std::clamp(1.6604910f * r2 - 0.5876411f * g2 - 0.0728499f * b2, 0.0f, 1.0f);
    g7 = std::clamp(-0.1245505f * r2 + 1.1328999f * g2 - 0.0083494f * b2, 0.0f, 1.0f);
    b7 = std::clamp(-0.0181508f * r2 - 0.1005789f * g2 + 1.1187297f * b2, 0.0f, 1.0f);
}

// Exact linear Display P3 (D65, CICP 12) -> linear Rec.2020 (D65, CICP 9) 3x3 matrix
inline void p3_to_rgb2020(float rp, float gp, float bp, float& r2, float& g2, float& b2) {
    r2 = std::max(0.0f, 0.7538330f * rp + 0.1985974f * gp + 0.0475696f * bp);
    g2 = std::max(0.0f, 0.0457438f * rp + 0.9417772f * gp + 0.0124789f * bp);
    b2 = std::max(0.0f, -0.0012103f * rp + 0.0176017f * gp + 0.9836086f * bp);
}

// Exact linear Display P3 (D65, CICP 12) -> linear BT.709 / sRGB (D65, CICP 1) 3x3 matrix
inline void p3_to_rgb709(float rp, float gp, float bp, float& r7, float& g7, float& b7) {
    r7 = std::clamp(1.2249402f * rp - 0.2249402f * gp, 0.0f, 1.0f);
    g7 = std::clamp(-0.0420570f * rp + 1.0420570f * gp, 0.0f, 1.0f);
    b7 = std::clamp(-0.0196376f * rp - 0.0786360f * gp + 1.0982736f * bp, 0.0f, 1.0f);
}

// Analytical HDR normalization: converts 16-bit HDR RGB from (primaries, transfer) into
// canonical 16-bit Rec.2020 PQ (ITU-R BT.2100). Supports:
//   - transfer 16 (PQ) with primaries 12 (Display P3) or 1 (BT.709)
//   - transfer 18 (HLG: inverse OETF + BT.2100 OOTF gamma=1.2 @ 1000 nits -> 203 nits = 1.0)
//     with primaries 9 (Rec.2020), 12 (Display P3), or 1 (BT.709).
inline void normalize_hdr16_to_rec2020_pq(
    std::vector<uint16_t>& pixels,
    uint8_t src_primaries,
    uint8_t src_transfer) {
    const size_t npix = pixels.size() / 3;
    const bool is_hlg = (src_transfer == 18);
    const auto& pq_lut = pq_eotf_lut();
    const auto& hlg_lut = hlg_inv_oetf_lut();

    // Scene luminance weights in source primaries for ITU-R BT.2100 HLG OOTF
    float kr = 0.2627f, kg = 0.6780f, kb = 0.0593f;  // Rec.2020 default
    if (src_primaries == 12) {
        kr = 0.2289746f; kg = 0.6917385f; kb = 0.0792869f;  // Display P3 (D65)
    } else if (src_primaries == 1) {
        kr = 0.2126f; kg = 0.7152f; kb = 0.0722f;           // BT.709
    }
    constexpr float kHlgRefPeakRel = 1000.0f / kSdrWhiteNits;  // 1000 nits / 203 nits

    for (size_t i = 0; i < npix; ++i) {
        const uint16_t r16 = pixels[3 * i + 0];
        const uint16_t g16 = pixels[3 * i + 1];
        const uint16_t b16 = pixels[3 * i + 2];

        float rl = 0.0f, gl = 0.0f, bl = 0.0f;
        if (is_hlg) {
            const float rs = hlg_lut[r16];
            const float gs = hlg_lut[g16];
            const float bs = hlg_lut[b16];
            const float ys = kr * rs + kg * gs + kb * bs;
            if (ys > 1e-12f) {
                const float gain = kHlgRefPeakRel * std::pow(ys, 0.2f);  // gamma - 1 = 1.2 - 1 = 0.2
                rl = rs * gain;
                gl = gs * gain;
                bl = bs * gain;
            }
        } else {
            rl = pq_lut[r16];
            gl = pq_lut[g16];
            bl = pq_lut[b16];
        }

        float r2 = rl, g2 = gl, b2 = bl;
        if (src_primaries == 12) {
            p3_to_rgb2020(rl, gl, bl, r2, g2, b2);
        } else if (src_primaries == 1) {
            rgb709_to_rgb2020(rl, gl, bl, r2, g2, b2);
        }

        pixels[3 * i + 0] = linear_to_pq16(r2);
        pixels[3 * i + 1] = linear_to_pq16(g2);
        pixels[3 * i + 2] = linear_to_pq16(b2);
    }
}

// Convert 16-bit Rec.2020 PQ RGB image into linear float32 RGB (1.0 == 203 nits).
inline std::vector<float> pq16_to_linear_rec2020(const ImageRGB16& hdr) {
    const auto& lut = pq_eotf_lut();
    const size_t n = hdr.pixels.size();
    std::vector<float> lin(n);
    for (size_t i = 0; i < n; ++i) {
        lin[i] = lut[hdr.pixels[i]];
    }
    return lin;
}

// Deterministic luminance-preserving shoulder tone-mapper: linear Rec.2020 -> 8-bit sRGB (BT.709).
inline ImageRGB8 tonemap_rec2020_linear_to_srgb8(
    const std::vector<float>& hdr_lin_2020,
    uint32_t width,
    uint32_t height,
    const ImageMetadata& src_meta) {
    const size_t npix = static_cast<size_t>(width) * height;
    float max_l = 1.0f;
    for (size_t i = 0; i < npix; ++i) {
        float l = 0.2627f * hdr_lin_2020[3 * i + 0]
                + 0.6780f * hdr_lin_2020[3 * i + 1]
                + 0.0593f * hdr_lin_2020[3 * i + 2];
        if (l > max_l) max_l = l;
    }

    constexpr float knee = 0.8f;
    const float span = std::max(1e-6f, max_l - knee);
    const float t_max = span / (1.0f + span / (1.0f - knee));

    ImageRGB8 out;
    out.width = width;
    out.height = height;
    out.pixels.resize(npix * 3);
    out.meta.exif = src_meta.exif;
    out.meta.xmp = src_meta.xmp;

    for (size_t i = 0; i < npix; ++i) {
        float r2 = hdr_lin_2020[3 * i + 0];
        float g2 = hdr_lin_2020[3 * i + 1];
        float b2 = hdr_lin_2020[3 * i + 2];
        float l = 0.2627f * r2 + 0.6780f * g2 + 0.0593f * b2;
        float sc = 1.0f;
        if (max_l > 1.0f && l > knee) {
            float t = (l - knee) / (1.0f + (l - knee) / (1.0f - knee));
            float mapped = knee + (1.0f - knee) * (t / std::max(t_max, 1e-6f));
            sc = mapped / std::max(l, 1e-6f);
        }
        float r7, g7, b7;
        rgb2020_to_rgb709(r2 * sc, g2 * sc, b2 * sc, r7, g7, b7);
        out.pixels[3 * i + 0] = linear_to_srgb8(r7);
        out.pixels[3 * i + 1] = linear_to_srgb8(g7);
        out.pixels[3 * i + 2] = linear_to_srgb8(b7);
    }
    return out;
}

#ifndef TRUEHDR_NO_LCMS2
// Standard compact sRGB ICC profile built via LittleCMS (cached).
inline const std::vector<uint8_t>& standard_srgb_icc() {
    static const std::vector<uint8_t> prof = [] {
        cmsHPROFILE h = cmsCreate_sRGBProfile();
        cmsUInt32Number sz = 0;
        cmsSaveProfileToMem(h, nullptr, &sz);
        std::vector<uint8_t> bytes(sz);
        cmsSaveProfileToMem(h, bytes.data(), &sz);
        cmsCloseProfile(h);
        return bytes;
    }();
    return prof;
}

// Standard compact Rec.2020 ICC profile (D65 white, Rec.2020 primaries, gamma 2.2) built via LittleCMS
// for ISO 21496-1 alternate application color space tagging in Ultra HDR gain map JPEGs.
inline const std::vector<uint8_t>& standard_rec2020_icc() {
    static const std::vector<uint8_t> prof = [] {
        cmsCIExyY white{0.3127, 0.3290, 1.0};
        cmsCIExyYTRIPLE primaries{
            {0.708, 0.292, 1.0},  // Red
            {0.170, 0.797, 1.0},  // Green
            {0.131, 0.046, 1.0},  // Blue
        };
        cmsToneCurve* gamma = cmsBuildGamma(nullptr, 2.2);
        cmsToneCurve* curves[3] = {gamma, gamma, gamma};
        cmsHPROFILE h = cmsCreateRGBProfile(&white, &primaries, curves);
        cmsFreeToneCurve(gamma);
        cmsUInt32Number sz = 0;
        cmsSaveProfileToMem(h, nullptr, &sz);
        std::vector<uint8_t> bytes(sz);
        cmsSaveProfileToMem(h, bytes.data(), &sz);
        cmsCloseProfile(h);
        return bytes;
    }();
    return prof;
}
#endif  // !TRUEHDR_NO_LCMS2

// ---------------------------------------------------------------------------
// Exact float32 RGB -> YUV 4:2:0 converters (eliminates libheif BT.601 mismatch!)
// ---------------------------------------------------------------------------

// 8-bit sRGB -> YUV 4:2:0 using exact ITU-R BT.709 matrix (Kr=0.2126, Kb=0.0722) full range [0..255].
inline YUV420Image8 rgb8_to_yuv420_bt709_full(const ImageRGB8& img) {
    YUV420Image8 out;
    out.width = img.width;
    out.height = img.height;
    out.uv_width = (img.width + 1) / 2;
    out.uv_height = (img.height + 1) / 2;
    out.y.resize(static_cast<size_t>(out.width) * out.height);
    out.u.resize(static_cast<size_t>(out.uv_width) * out.uv_height);
    out.v.resize(static_cast<size_t>(out.uv_width) * out.uv_height);

    constexpr float Kr = 0.2126f;
    constexpr float Kg = 0.7152f;
    constexpr float Kb = 0.0722f;
    constexpr float u_scale = 0.5f / (1.0f - Kb);
    constexpr float v_scale = 0.5f / (1.0f - Kr);

    for (uint32_t y = 0; y < img.height; ++y) {
        for (uint32_t x = 0; x < img.width; ++x) {
            const size_t idx = (static_cast<size_t>(y) * img.width + x) * 3;
            float r = img.pixels[idx + 0] / 255.0f;
            float g = img.pixels[idx + 1] / 255.0f;
            float b = img.pixels[idx + 2] / 255.0f;
            float luma = Kr * r + Kg * g + Kb * b;
            out.y[static_cast<size_t>(y) * out.width + x] =
                static_cast<uint8_t>(std::lround(std::clamp(luma, 0.0f, 1.0f) * 255.0f));
        }
    }

    for (uint32_t cy = 0; cy < out.uv_height; ++cy) {
        const uint32_t y0 = cy * 2;
        const uint32_t y1 = std::min(y0 + 1, img.height - 1);
        for (uint32_t cx = 0; cx < out.uv_width; ++cx) {
            const uint32_t x0 = cx * 2;
            const uint32_t x1 = std::min(x0 + 1, img.width - 1);
            float u_sum = 0.0f, v_sum = 0.0f;
            const uint32_t xs[2] = {x0, x1};
            const uint32_t ys[2] = {y0, y1};
            for (uint32_t py : ys) {
                for (uint32_t px : xs) {
                    const size_t idx = (static_cast<size_t>(py) * img.width + px) * 3;
                    float r = img.pixels[idx + 0] / 255.0f;
                    float g = img.pixels[idx + 1] / 255.0f;
                    float b = img.pixels[idx + 2] / 255.0f;
                    float luma = Kr * r + Kg * g + Kb * b;
                    u_sum += (b - luma) * u_scale;
                    v_sum += (r - luma) * v_scale;
                }
            }
            // ITU-T H.273 full-range 8-bit neutral chroma center is 128.0 (not 0.5*255 = 127.5)
            const float cb = 128.0f + (u_sum * 0.25f) * 255.0f;
            const float cr = 128.0f + (v_sum * 0.25f) * 255.0f;
            const size_t cidx = static_cast<size_t>(cy) * out.uv_width + cx;
            out.u[cidx] = static_cast<uint8_t>(std::lround(std::clamp(cb, 0.0f, 255.0f)));
            out.v[cidx] = static_cast<uint8_t>(std::lround(std::clamp(cr, 0.0f, 255.0f)));
        }
    }
    return out;
}

// 16-bit Rec.2020 PQ RGB -> 10-bit YUV 4:2:0 using exact ITU-R BT.2020 NCL matrix
// (Kr=0.2627, Kb=0.0593) and BT.2100 standard LIMITED range (Y: 64..940, CbCr: 64..960)
// for clean HEVC Main 10 (profile_idc = 2) GPU hardware decoding!
inline YUV420Image10 rgb16_to_yuv420_bt2020_limited10(const ImageRGB16& img) {
    YUV420Image10 out;
    out.width = img.width;
    out.height = img.height;
    out.uv_width = (img.width + 1) / 2;
    out.uv_height = (img.height + 1) / 2;
    out.y.resize(static_cast<size_t>(out.width) * out.height);
    out.u.resize(static_cast<size_t>(out.uv_width) * out.uv_height);
    out.v.resize(static_cast<size_t>(out.uv_width) * out.uv_height);

    constexpr float Kr = 0.2627f;
    constexpr float Kg = 0.6780f;
    constexpr float Kb = 0.0593f;
    constexpr float u_scale = 0.5f / (1.0f - Kb);
    constexpr float v_scale = 0.5f / (1.0f - Kr);
    constexpr float inv65535 = 1.0f / 65535.0f;

    for (uint32_t y = 0; y < img.height; ++y) {
        for (uint32_t x = 0; x < img.width; ++x) {
            const size_t idx = (static_cast<size_t>(y) * img.width + x) * 3;
            float r = img.pixels[idx + 0] * inv65535;
            float g = img.pixels[idx + 1] * inv65535;
            float b = img.pixels[idx + 2] * inv65535;
            float luma = Kr * r + Kg * g + Kb * b;
            float y10 = 64.0f + 876.0f * std::clamp(luma, 0.0f, 1.0f);
            out.y[static_cast<size_t>(y) * out.width + x] =
                static_cast<uint16_t>(std::lround(std::clamp(y10, 0.0f, 1023.0f)));
        }
    }

    for (uint32_t cy = 0; cy < out.uv_height; ++cy) {
        const uint32_t y0 = cy * 2;
        const uint32_t y1 = std::min(y0 + 1, img.height - 1);
        for (uint32_t cx = 0; cx < out.uv_width; ++cx) {
            const uint32_t x0 = cx * 2;
            const uint32_t x1 = std::min(x0 + 1, img.width - 1);
            float u_sum = 0.0f, v_sum = 0.0f;
            const uint32_t xs[2] = {x0, x1};
            const uint32_t ys[2] = {y0, y1};
            for (uint32_t py : ys) {
                for (uint32_t px : xs) {
                    const size_t idx = (static_cast<size_t>(py) * img.width + px) * 3;
                    float r = img.pixels[idx + 0] * inv65535;
                    float g = img.pixels[idx + 1] * inv65535;
                    float b = img.pixels[idx + 2] * inv65535;
                    float luma = Kr * r + Kg * g + Kb * b;
                    u_sum += (b - luma) * u_scale;
                    v_sum += (r - luma) * v_scale;
                }
            }
            float cb10 = 512.0f + 896.0f * (u_sum * 0.25f);
            float cr10 = 512.0f + 896.0f * (v_sum * 0.25f);
            const size_t cidx = static_cast<size_t>(cy) * out.uv_width + cx;
            out.u[cidx] = static_cast<uint16_t>(std::lround(std::clamp(cb10, 0.0f, 1023.0f)));
            out.v[cidx] = static_cast<uint16_t>(std::lround(std::clamp(cr10, 0.0f, 1023.0f)));
        }
    }
    return out;
}

}  // namespace truehdr
