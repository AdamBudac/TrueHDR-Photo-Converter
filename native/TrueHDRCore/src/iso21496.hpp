#pragma once

#include "color_math.hpp"
#include "common.hpp"

#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <limits>
#include <vector>

namespace truehdr {

// Adobe / ISO 21496-1 standard gain map offset (1/64 = 0.015625)
inline constexpr float kGainMapOffset = 1.0f / 64.0f;

struct Iso21496Metadata {
    bool is_multichannel = true;
    bool use_base_color_space = false;  // false => application space is Rec.2020 (alternate in SDR-first)
    double base_hdr_headroom_ev = 0.0;
    double alternate_hdr_headroom_ev = 0.0;
    std::array<double, 3> gain_map_min_ev{0.0, 0.0, 0.0};
    std::array<double, 3> gain_map_max_ev{0.0, 0.0, 0.0};
    std::array<double, 3> gamma{1.0, 1.0, 1.0};
    std::array<double, 3> base_offset{kGainMapOffset, kGainMapOffset, kGainMapOffset};
    std::array<double, 3> alternate_offset{kGainMapOffset, kGainMapOffset, kGainMapOffset};
};

struct GainMapComputation {
    ImageRGB8 gain_map;  // 8-bit 3-channel RGB gain map [0..255]
    Iso21496Metadata meta;
    float hdr_peak_linear = 1.01f;  // linear peak relative to 203 nits
};

// Shared ISO 21496-1 Gain Map engine used uniformly by JPEG, AVIF, HEIC, and JXL.
// Always works in Rec.2020 linear light (1.0 == 203 nits) so full Rec.2020 highlights
// outside sRGB are faithfully preserved. Supports both SDR-first and Adobe HDR-first!
inline GainMapComputation compute_iso21496_gain_map(
    const std::vector<float>& hdr_lin_2020,
    const ImageRGB8& sdr_srgb8,
    truehdr_gm_direction_t direction) {
    const uint32_t w = sdr_srgb8.width;
    const uint32_t h = sdr_srgb8.height;
    const size_t npix = static_cast<size_t>(w) * h;
    const auto& srgb_lut = srgb_eotf_lut();

    std::vector<float> log_gain(npix * 3);
    float peak_lin = 205.0f / kSdrWhiteNits;
    std::array<float, 3> min_ev{
        std::numeric_limits<float>::infinity(),
        std::numeric_limits<float>::infinity(),
        std::numeric_limits<float>::infinity()};
    std::array<float, 3> max_ev{
        -std::numeric_limits<float>::infinity(),
        -std::numeric_limits<float>::infinity(),
        -std::numeric_limits<float>::infinity()};

    const bool hdr_first = (direction == TRUEHDR_GM_HDR_FIRST);

    for (size_t i = 0; i < npix; ++i) {
        const float r7 = srgb_lut[sdr_srgb8.pixels[3 * i + 0]];
        const float g7 = srgb_lut[sdr_srgb8.pixels[3 * i + 1]];
        const float b7 = srgb_lut[sdr_srgb8.pixels[3 * i + 2]];
        float sdr2[3];
        rgb709_to_rgb2020(r7, g7, b7, sdr2[0], sdr2[1], sdr2[2]);

        const float hdr2[3] = {
            std::max(0.0f, hdr_lin_2020[3 * i + 0]),
            std::max(0.0f, hdr_lin_2020[3 * i + 1]),
            std::max(0.0f, hdr_lin_2020[3 * i + 2]),
        };

        for (int c = 0; c < 3; ++c) {
            if (hdr2[c] > peak_lin) peak_lin = hdr2[c];
            // ISO 21496-1: gain = log2((alternate + alt_offset) / (base + base_offset))
            const float base_v = hdr_first ? hdr2[c] : sdr2[c];
            const float alt_v = hdr_first ? sdr2[c] : hdr2[c];
            const float lg = std::log2((alt_v + kGainMapOffset) / (base_v + kGainMapOffset));
            log_gain[3 * i + c] = lg;
            if (lg < min_ev[c]) min_ev[c] = lg;
            if (lg > max_ev[c]) max_ev[c] = lg;
        }
    }

    for (int c = 0; c < 3; ++c) {
        if (!std::isfinite(min_ev[c])) min_ev[c] = 0.0f;
        if (!std::isfinite(max_ev[c])) max_ev[c] = 0.001f;
        if (max_ev[c] < min_ev[c] + 1e-4f) {
            max_ev[c] = min_ev[c] + 1e-4f;
        }
    }

    GainMapComputation out;
    out.hdr_peak_linear = peak_lin;
    out.gain_map.width = w;
    out.gain_map.height = h;
    out.gain_map.pixels.resize(npix * 3);

    const std::array<float, 3> inv_span{
        1.0f / (max_ev[0] - min_ev[0]),
        1.0f / (max_ev[1] - min_ev[1]),
        1.0f / (max_ev[2] - min_ev[2]),
    };

    for (size_t i = 0; i < npix; ++i) {
        for (int c = 0; c < 3; ++c) {
            float n = (log_gain[3 * i + c] - min_ev[c]) * inv_span[c];
            out.gain_map.pixels[3 * i + c] =
                static_cast<uint8_t>(std::lround(std::clamp(n, 0.0f, 1.0f) * 255.0f));
        }
    }

    const double peak_ev = std::max(0.01, std::log2(static_cast<double>(peak_lin)));
    out.meta.is_multichannel = true;
    // Working space is always Rec.2020:
    //   - In HDR-first, base IS Rec.2020 -> use_base_color_space = true.
    //   - In SDR-first, alternate IS Rec.2020 -> use_base_color_space = false.
    out.meta.use_base_color_space = hdr_first;
    out.meta.base_hdr_headroom_ev = hdr_first ? peak_ev : 0.0;
    out.meta.alternate_hdr_headroom_ev = hdr_first ? 0.0 : peak_ev;
    for (int c = 0; c < 3; ++c) {
        out.meta.gain_map_min_ev[c] = static_cast<double>(min_ev[c]);
        out.meta.gain_map_max_ev[c] = static_cast<double>(max_ev[c]);
        out.meta.gamma[c] = 1.0;
        out.meta.base_offset[c] = kGainMapOffset;
        out.meta.alternate_offset[c] = kGainMapOffset;
    }
    return out;
}

// ---------------------------------------------------------------------------
// Exact ISO/IEC 21496-1:2025 Clause C.2.2 binary serializer (big-endian)
//   include_tmap_version_byte = true  -> HEIF 'tmap' item payload (ISO/IEC 23008-12:2024)
//   include_tmap_version_byte = false -> JXL 'jhgm' gain_map_metadata / JPEG APP2
// ---------------------------------------------------------------------------
inline std::vector<uint8_t> serialize_iso21496_metadata(
    const Iso21496Metadata& m,
    bool include_tmap_version_byte) {
    std::vector<uint8_t> buf;
    buf.reserve(include_tmap_version_byte ? 142 : 141);

    auto push_u8 = [&](uint8_t v) { buf.push_back(v); };
    auto push_u16 = [&](uint16_t v) {
        buf.push_back(static_cast<uint8_t>((v >> 8) & 0xFF));
        buf.push_back(static_cast<uint8_t>(v & 0xFF));
    };
    auto push_u32 = [&](uint32_t v) {
        buf.push_back(static_cast<uint8_t>((v >> 24) & 0xFF));
        buf.push_back(static_cast<uint8_t>((v >> 16) & 0xFF));
        buf.push_back(static_cast<uint8_t>((v >> 8) & 0xFF));
        buf.push_back(static_cast<uint8_t>(v & 0xFF));
    };
    auto push_i32 = [&](int32_t v) { push_u32(static_cast<uint32_t>(v)); };

    constexpr uint32_t kDen = 1000000u;
    auto to_ufrac = [&](double v) -> std::pair<uint32_t, uint32_t> {
        double clamped = std::max(0.0, v);
        return {static_cast<uint32_t>(std::llround(clamped * kDen)), kDen};
    };
    auto to_sfrac = [&](double v) -> std::pair<int32_t, uint32_t> {
        return {static_cast<int32_t>(std::llround(v * kDen)), kDen};
    };

    if (include_tmap_version_byte) {
        push_u8(0);  // ToneMapImage version = 0
    }
    push_u16(0);  // minimum_version = 0
    push_u16(0);  // writer_version = 0

    const uint8_t flags = static_cast<uint8_t>(
        (m.is_multichannel ? 0x80u : 0x00u) |
        (m.use_base_color_space ? 0x40u : 0x00u));
    push_u8(flags);

    const auto [base_hr_n, base_hr_d] = to_ufrac(m.base_hdr_headroom_ev);
    const auto [alt_hr_n, alt_hr_d] = to_ufrac(m.alternate_hdr_headroom_ev);
    push_u32(base_hr_n);
    push_u32(base_hr_d);
    push_u32(alt_hr_n);
    push_u32(alt_hr_d);

    const int channels = m.is_multichannel ? 3 : 1;
    for (int c = 0; c < channels; ++c) {
        const auto [mn_n, mn_d] = to_sfrac(m.gain_map_min_ev[c]);
        const auto [mx_n, mx_d] = to_sfrac(m.gain_map_max_ev[c]);
        const auto [gm_n, gm_d] = to_ufrac(m.gamma[c]);
        const auto [bo_n, bo_d] = to_sfrac(m.base_offset[c]);
        const auto [ao_n, ao_d] = to_sfrac(m.alternate_offset[c]);
        push_i32(mn_n); push_u32(mn_d);
        push_i32(mx_n); push_u32(mx_d);
        push_u32(gm_n); push_u32(gm_d);
        push_i32(bo_n); push_u32(bo_d);
        push_i32(ao_n); push_u32(ao_d);
    }
    return buf;
}

}  // namespace truehdr
