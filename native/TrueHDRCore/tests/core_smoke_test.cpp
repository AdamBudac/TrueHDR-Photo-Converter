#include "truehdr_core.h"

#define TRUEHDR_NO_LCMS2
#include "../src/iso21496.hpp"

#include <avif/avif.h>
#include <libheif/heif.h>
#include <OpenEXR/ImfFrameBuffer.h>
#include <OpenEXR/ImfInputFile.h>
#include <OpenEXR/ImfStandardAttributes.h>
#include <png.h>

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdint>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <string>
#include <vector>

namespace fs = std::filesystem;

static std::vector<uint8_t> read_bytes(const fs::path& p) {
    std::ifstream ifs(p, std::ios::binary | std::ios::ate);
    if (!ifs) throw std::runtime_error("Cannot open " + p.string());
    const auto sz = ifs.tellg();
    ifs.seekg(0);
    std::vector<uint8_t> out(static_cast<size_t>(sz));
    ifs.read(reinterpret_cast<char*>(out.data()), sz);
    return out;
}

static size_t count_substr(const std::vector<uint8_t>& buf, const char* needle) {
    const size_t nlen = std::strlen(needle);
    size_t count = 0;
    for (size_t i = 0; i + nlen <= buf.size(); ++i) {
        if (std::memcmp(buf.data() + i, needle, nlen) == 0) {
            ++count;
            i += nlen - 1;
        }
    }
    return count;
}

static int find_hvcc_profile_idc(const std::vector<uint8_t>& buf) {
    const char tag[4] = {'h', 'v', 'c', 'C'};
    for (size_t i = 0; i + 6 < buf.size(); ++i) {
        if (std::memcmp(buf.data() + i, tag, 4) == 0) {
            return static_cast<int>(buf[i + 5] & 0x1F);
        }
    }
    return -1;
}

static bool write_cicp_png_rgb8(
    const fs::path& path,
    uint32_t w,
    uint32_t h,
    const uint8_t* rgb,
    uint8_t primaries,
    uint8_t transfer) {
    FILE* fp = _wfopen(path.c_str(), L"wb");
    if (!fp) return false;
    png_structp p = png_create_write_struct(PNG_LIBPNG_VER_STRING, nullptr, nullptr, nullptr);
    png_infop info = p ? png_create_info_struct(p) : nullptr;
    if (!p || !info) {
        if (p) png_destroy_write_struct(&p, &info);
        std::fclose(fp);
        return false;
    }
    png_init_io(p, fp);
    png_set_IHDR(p, info, w, h, 8, PNG_COLOR_TYPE_RGB,
                 PNG_INTERLACE_NONE, PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
#ifdef PNG_cICP_SUPPORTED
    png_set_cICP(p, info, primaries, transfer, 0, 1);
#endif
    png_write_info(p, info);
    std::vector<png_bytep> rows(h);
    for (uint32_t y = 0; y < h; ++y) {
        rows[y] = const_cast<png_bytep>(rgb + static_cast<size_t>(y) * w * 3);
    }
    png_write_image(p, rows.data());
    png_write_end(p, nullptr);
    png_destroy_write_struct(&p, &info);
    std::fclose(fp);
    return true;
}

static bool write_cicp_png_rgb16(
    const fs::path& path,
    uint32_t w,
    uint32_t h,
    const uint16_t* rgb,
    uint8_t primaries,
    uint8_t transfer) {
    FILE* fp = _wfopen(path.c_str(), L"wb");
    if (!fp) return false;
    png_structp p = png_create_write_struct(PNG_LIBPNG_VER_STRING, nullptr, nullptr, nullptr);
    png_infop info = p ? png_create_info_struct(p) : nullptr;
    if (!p || !info) {
        if (p) png_destroy_write_struct(&p, &info);
        std::fclose(fp);
        return false;
    }
    png_init_io(p, fp);
    png_set_IHDR(p, info, w, h, 16, PNG_COLOR_TYPE_RGB,
                 PNG_INTERLACE_NONE, PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
#ifdef PNG_cICP_SUPPORTED
    png_set_cICP(p, info, primaries, transfer, 0, 1);
#endif
    png_write_info(p, info);
    png_set_swap(p);
    std::vector<png_bytep> rows(h);
    for (uint32_t y = 0; y < h; ++y) {
        rows[y] = reinterpret_cast<png_bytep>(const_cast<uint16_t*>(rgb + static_cast<size_t>(y) * w * 3));
    }
    png_write_image(p, rows.data());
    png_write_end(p, nullptr);
    png_destroy_write_struct(&p, &info);
    std::fclose(fp);
    return true;
}

#define CHECK_OK(call) do { \
    truehdr_status_t _st = (call); \
    if (_st != TRUEHDR_OK) { \
        std::cerr << "FAIL: " #call " -> " << _st << " (" << truehdr_get_last_error() << ")\n"; \
        return 1; \
    } \
} while (0)

#define CHECK_COND(cond, msg) do { \
    if (!(cond)) { \
        std::cerr << "ASSERT FAIL: " << msg << "\n"; \
        return 1; \
    } \
} while (0)

int main() {
    std::cout << "Version: " << truehdr_get_version() << "\n";
    std::cout << "Caps   : 0x" << std::hex << truehdr_get_capabilities() << std::dec << "\n";

    // 0. Pure unit checks: Gain Map quality curve, odd-dim downscale, and HLG / Display P3 PQ analytical math
    {
        CHECK_COND(truehdr::compute_gain_map_quality(100) == 100, "gm_q(100) must be 100");
        CHECK_COND(truehdr::compute_gain_map_quality(99) == 89, "gm_q(99) must be 89");
        CHECK_COND(truehdr::compute_gain_map_quality(95) == 85, "gm_q(95) must be 85");
        CHECK_COND(truehdr::compute_gain_map_quality(90) == 80, "gm_q(90) must be 80");
        CHECK_COND(truehdr::compute_gain_map_quality(85) == 75, "gm_q(85) must be 75");
        CHECK_COND(truehdr::compute_gain_map_quality(80) == 70, "gm_q(80) must be 70");
        for (int q = 75; q <= 79; ++q) {
            CHECK_COND(truehdr::compute_gain_map_quality(q) == 70, "gm_q(75..79) must plateau at 70");
        }
        CHECK_COND(truehdr::compute_gain_map_quality(74) == 69, "gm_q(74) must be 69");
        CHECK_COND(truehdr::compute_gain_map_quality(50) == 45, "gm_q(50) must be 45");
        CHECK_COND(truehdr::compute_gain_map_quality(15) == 10, "gm_q(15) must be 10");
        for (int q = 10; q <= 14; ++q) {
            CHECK_COND(truehdr::compute_gain_map_quality(q) == 10, "gm_q(10..14) must plateau at 10");
        }
        CHECK_COND(truehdr::compute_gain_map_quality(9) == 9, "gm_q(9) must be 9");
        CHECK_COND(truehdr::compute_gain_map_quality(0) == 0, "gm_q(0) must be 0");
        for (int q = 0; q < 100; ++q) {
            CHECK_COND(
                truehdr::compute_gain_map_quality(q) <= truehdr::compute_gain_map_quality(q + 1),
                "compute_gain_map_quality must be monotonic");
        }

        // Odd dimension half-res downscale (129x129 -> 65x65) and small image guard (65x64 -> 65x64)
        {
            truehdr::ImageRGB8 odd_sdr;
            odd_sdr.width = 129; odd_sdr.height = 129;
            odd_sdr.pixels.assign(129u * 129u * 3u, 128u);
            std::vector<float> odd_hdr(129u * 129u * 3u, 2.0f);
            auto gm_odd = truehdr::compute_iso21496_gain_map(odd_hdr, odd_sdr, TRUEHDR_GM_SDR_FIRST, true);
            CHECK_COND(gm_odd.gain_map.width == 65 && gm_odd.gain_map.height == 65,
                       "129x129 half-res gain map must be ceil(129/2)=65x65");

            truehdr::ImageRGB8 small_sdr;
            small_sdr.width = 65; small_sdr.height = 64;
            small_sdr.pixels.assign(65u * 64u * 3u, 128u);
            std::vector<float> small_hdr(65u * 64u * 3u, 2.0f);
            auto gm_small = truehdr::compute_iso21496_gain_map(small_hdr, small_sdr, TRUEHDR_GM_SDR_FIRST, true);
            CHECK_COND(gm_small.gain_map.width == 65 && gm_small.gain_map.height == 64,
                       "65x64 (<128) gain map must skip downscaling to keep aspect delta < 1%");
        }

        // Analytical HLG (BT.2100 gamma=1.2 @ 1000 nits) -> Rec.2020 PQ check
        {
            const auto& pq_lut = truehdr::pq_eotf_lut();
            // E' = 0.75 (ITU-R BT.2408 diffuse white -> ~203 nits = 1.0) and E' = 1.0 (1000 nits = 4.926)
            std::vector<uint16_t> hlg_px = {49151u, 49151u, 49151u, 65535u, 65535u, 65535u};
            truehdr::normalize_hdr16_to_rec2020_pq(hlg_px, 9, 18);
            const float lin75 = pq_lut[hlg_px[0]];
            const float lin100 = pq_lut[hlg_px[3]];
            CHECK_COND(std::abs(lin75 - 1.0f) < 0.02f, "HLG E'=0.75 must map to ~203 nits (1.0)");
            CHECK_COND(std::abs(lin100 - (1000.0f / 203.0f)) < 0.05f, "HLG E'=1.0 must map to ~1000 nits");
        }

        // Analytical Display P3 PQ -> Rec.2020 PQ check
        {
            const auto& pq_lut = truehdr::pq_eotf_lut();
            const uint16_t pq_203 = truehdr::linear_to_pq16(1.0f);
            std::vector<uint16_t> p3_px = {pq_203, 0u, 0u, pq_203, pq_203, pq_203};
            truehdr::normalize_hdr16_to_rec2020_pq(p3_px, 12, 16);
            CHECK_COND(std::abs(pq_lut[p3_px[0]] - 0.7538f) < 0.01f, "P3 PQ red R->Rec.2020 mismatch");
            CHECK_COND(std::abs(pq_lut[p3_px[1]] - 0.0457f) < 0.01f, "P3 PQ red G->Rec.2020 mismatch");
            CHECK_COND(std::abs(pq_lut[p3_px[3]] - 1.0f) < 0.01f, "P3 PQ D65 white must stay 1.0");
        }
        // ITU-T H.273 full-range 8-bit YUV neutral chroma center check (must be 128, not 127.5)
        {
            truehdr::ImageRGB8 gray_img;
            gray_img.width = 4; gray_img.height = 4;
            gray_img.pixels.assign(4u * 4u * 3u, 64u);
            auto yuv = truehdr::rgb8_to_yuv420_bt709_full(gray_img);
            CHECK_COND(yuv.y[0] == 64u, "BT.709 full Y for neutral gray 64 must be 64");
            CHECK_COND(yuv.u[0] == 128u && yuv.v[0] == 128u, "BT.709 full Cb/Cr for neutral gray must be exact 128");
        }

        // Unified Gain Map [min_all, max_all] check: zero-gain pixels must encode as neutral gray (R==G==B)
        {
            truehdr::ImageRGB8 gm_sdr;
            gm_sdr.width = 4; gm_sdr.height = 4;
            gm_sdr.pixels.assign(4u * 4u * 3u, 0u);
            std::vector<float> gm_hdr(4u * 4u * 3u, 0.0f);
            // Pixel 0: zero-gain dark green (SDR == HDR); Pixel 1: red-only negative gain; Pixel 2: highlight boost
            gm_sdr.pixels[0] = 0; gm_sdr.pixels[1] = 15; gm_sdr.pixels[2] = 12;
            const auto& slut = truehdr::srgb_eotf_lut();
            truehdr::rgb709_to_rgb2020(slut[0], slut[15], slut[12], gm_hdr[0], gm_hdr[1], gm_hdr[2]);
            gm_sdr.pixels[3] = 200; gm_sdr.pixels[4] = 10; gm_sdr.pixels[5] = 10;
            gm_hdr[3] = 0.05f; gm_hdr[4] = 0.05f; gm_hdr[5] = 0.05f;
            gm_sdr.pixels[6] = 255; gm_sdr.pixels[7] = 255; gm_sdr.pixels[8] = 255;
            gm_hdr[6] = 3.0f; gm_hdr[7] = 2.0f; gm_hdr[8] = 2.0f;
            auto gmc = truehdr::compute_iso21496_gain_map(gm_hdr, gm_sdr, TRUEHDR_GM_SDR_FIRST, false);
            CHECK_COND(gmc.meta.gain_map_min_ev[0] == gmc.meta.gain_map_min_ev[1] &&
                       gmc.meta.gain_map_min_ev[1] == gmc.meta.gain_map_min_ev[2],
                       "Gain map min_ev must be unified across RGB channels");
            CHECK_COND(gmc.meta.gain_map_max_ev[0] == gmc.meta.gain_map_max_ev[1] &&
                       gmc.meta.gain_map_max_ev[1] == gmc.meta.gain_map_max_ev[2],
                       "Gain map max_ev must be unified across RGB channels");
            CHECK_COND(gmc.gain_map.pixels[0] == gmc.gain_map.pixels[1] &&
                       gmc.gain_map.pixels[1] == gmc.gain_map.pixels[2],
                       "Zero-gain pixel must encode as strictly neutral gray (R==G==B) in gain map");
        }

        std::cout << "[Unit checks] compute_gain_map_quality + odd/tiny GM + HLG/P3-PQ + BT.709 128 + neutral GM OK\n";
    }

    const fs::path tmp = fs::temp_directory_path() / "truehdr_core_smoke";
    fs::create_directories(tmp);

    // 640x640 triggers 512x512 HEIF grid AND 4x4 AVIF tiling!
    constexpr uint32_t W = 640, H = 640;
    std::vector<uint8_t> sdr(static_cast<size_t>(W) * H * 3);
    std::vector<uint16_t> hdr(static_cast<size_t>(W) * H * 3);

    for (uint32_t y = 0; y < H; ++y) {
        for (uint32_t x = 0; x < W; ++x) {
            const size_t i = (static_cast<size_t>(y) * W + x) * 3;
            if (x < 64 && y < 64) {
                sdr[i] = 0; sdr[i + 1] = 0; sdr[i + 2] = 0;
                hdr[i] = 10; hdr[i + 1] = 10; hdr[i + 2] = 10;
            } else if (x >= 128 && x < 256 && y >= 128 && y < 256) {
                sdr[i] = 255; sdr[i + 1] = 220; sdr[i + 2] = 240;
                hdr[i] = 46000; hdr[i + 1] = 42000; hdr[i + 2] = 44000;  // ~600 nit peak
            } else {
                sdr[i] = 220; sdr[i + 1] = 20; sdr[i + 2] = 20;  // saturated red
                hdr[i] = 45000; hdr[i + 1] = 5000; hdr[i + 2] = 5000;
            }
        }
    }

    const auto sdr_png = (tmp / "in_sdr.png").string();
    const auto hdr_png = (tmp / "in_hdr.png").string();
    CHECK_OK(truehdr_write_png_rgb8(sdr_png.c_str(), W, H, sdr.data()));
    CHECK_OK(truehdr_write_png_rgb16(hdr_png.c_str(), W, H, hdr.data()));

    // 1. SDR outputs (4 codecs, including both libjpeg-turbo and jpegli for JPEG)
    CHECK_OK(truehdr_encode_sdr_jpeg(sdr_png.c_str(), (tmp / "sdr.jpg").string().c_str(), 95));
    CHECK_OK(truehdr_encode_sdr_jpeg_ex(sdr_png.c_str(), (tmp / "sdr_jpegli.jpg").string().c_str(), 95, TRUEHDR_JPEG_JPEGLI));
    {
        auto b = read_bytes(tmp / "sdr_jpegli.jpg");
        // Verify SOF0 (0xFF 0xC0) Baseline DCT marker is present (never SOF2 0xFF 0xC2 progressive)
        bool has_sof0 = false, has_sof2 = false;
        for (size_t i = 0; i + 1 < b.size(); ++i) {
            if (b[i] == 0xFF && b[i + 1] == 0xC0) has_sof0 = true;
            if (b[i] == 0xFF && b[i + 1] == 0xC2) has_sof2 = true;
        }
        std::cout << "[SDR JPEG jpegli] size=" << b.size() << " sof0=" << has_sof0 << " sof2=" << has_sof2 << "\n";
        CHECK_COND(has_sof0 && !has_sof2, "SDR jpegli must emit SOF0 Baseline DCT (never progressive SOF2)");
    }
    CHECK_OK(truehdr_encode_sdr_avif(sdr_png.c_str(), (tmp / "sdr.avif").string().c_str(), 85));
    {
        auto b = read_bytes(tmp / "sdr.avif");
        std::cout << "[SDR AVIF] size=" << b.size() << " nclx=" << count_substr(b, "nclx")
                  << " prof=" << count_substr(b, "prof") << "\n";
        CHECK_COND(count_substr(b, "nclx") >= 1, "SDR AVIF must contain colr(nclx)");
        CHECK_COND(count_substr(b, "prof") == 0, "SDR AVIF must omit redundant colr(prof)");
    }
    CHECK_OK(truehdr_encode_sdr_heic(sdr_png.c_str(), (tmp / "sdr.heic").string().c_str(), 85));
    CHECK_OK(truehdr_encode_sdr_jxl(sdr_png.c_str(), (tmp / "sdr.jxl").string().c_str(), 90));

    // Verify SDR HEIC: grid + colr(nclx) + Main profile (idc=1)
    {
        auto b = read_bytes(tmp / "sdr.heic");
        int pidc = find_hvcc_profile_idc(b);
        std::cout << "[SDR HEIC] size=" << b.size() << " grid=" << count_substr(b, "grid")
                  << " nclx=" << count_substr(b, "nclx") << " profile_idc=" << pidc << "\n";
        CHECK_COND(count_substr(b, "grid") >= 1, "SDR HEIC must use 512x512 grid");
        CHECK_COND(count_substr(b, "nclx") >= 1, "SDR HEIC must contain colr(nclx)");
        CHECK_COND(pidc == 1 || pidc == 3, "SDR HEIC must emit HEVC Main (1) or Main Still Picture (3)");
    }

    // 2. HDR PQ outputs (3 codecs)
    CHECK_OK(truehdr_encode_hdr_pq_avif(hdr_png.c_str(), (tmp / "hdr_pq.avif").string().c_str(), 85));
    CHECK_OK(truehdr_encode_hdr_pq_heic(hdr_png.c_str(), (tmp / "hdr_pq.heic").string().c_str(), 85));
    CHECK_OK(truehdr_encode_hdr_pq_jxl(hdr_png.c_str(), (tmp / "hdr_pq.jxl").string().c_str(), 90));

    // Verify HDR PQ HEIC: grid + colr(nclx) + NO prof ICC + TRUE HEVC Main 10 (profile_idc == 2)!!
    {
        auto b = read_bytes(tmp / "hdr_pq.heic");
        int pidc = find_hvcc_profile_idc(b);
        std::cout << "[HDR PQ HEIC] size=" << b.size() << " grid=" << count_substr(b, "grid")
                  << " nclx=" << count_substr(b, "nclx") << " prof=" << count_substr(b, "prof")
                  << " profile_idc=" << pidc << "\n";
        CHECK_COND(count_substr(b, "grid") >= 1, "HDR PQ HEIC must use 512x512 grid");
        CHECK_COND(count_substr(b, "nclx") >= 1, "HDR PQ HEIC must contain colr(nclx)");
        CHECK_COND(count_substr(b, "prof") == 0, "HDR PQ HEIC must omit conflicting PNG ICC");
        CHECK_COND(pidc == 2, "HDR PQ HEIC must emit pure HEVC Main 10 profile_idc == 2 (not RExt 4)");
    }

    // Verify HDR PQ AVIF: clean CICP 9/16/9, NO prof ICC
    {
        auto b = read_bytes(tmp / "hdr_pq.avif");
        std::cout << "[HDR PQ AVIF] size=" << b.size() << " nclx=" << count_substr(b, "nclx")
                  << " prof=" << count_substr(b, "prof") << "\n";
        CHECK_COND(count_substr(b, "nclx") >= 1, "HDR PQ AVIF must contain nclx");
        CHECK_COND(count_substr(b, "prof") == 0, "HDR PQ AVIF must omit conflicting PNG ICC");
    }

    // 3. HDR Gain Map outputs — BOTH SDR-first AND HDR-first!
    CHECK_OK(truehdr_encode_hdr_gm_jpeg(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm.jpg").string().c_str(), 95));
    CHECK_OK(truehdr_encode_hdr_gm_jpeg_ex(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_jpegli.jpg").string().c_str(), 95, TRUEHDR_JPEG_JPEGLI));
    CHECK_OK(truehdr_encode_hdr_gm_jpeg(hdr_png.c_str(), nullptr, (tmp / "hdr_gm_auto.jpg").string().c_str(), 95));
    for (const char* name : {"hdr_gm.jpg", "hdr_gm_jpegli.jpg"}) {
        auto b = read_bytes(tmp / name);
        size_t iso_cnt = count_substr(b, "urn:iso:std:iso:ts:21496:-1");
        std::cout << "[Ultra HDR JPEG " << name << "] size=" << b.size() << " ISO_APP2_total=" << iso_cnt << "\n";
        CHECK_COND(iso_cnt == 2, "Ultra HDR JPEG must have exactly 1 ISO APP2 in primary + 1 in gainmap (total=2)");
    }

    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_sdrfirst.avif").string().c_str(), 85, TRUEHDR_GM_SDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_hdrfirst.avif").string().c_str(), 85, TRUEHDR_GM_HDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_q95.avif").string().c_str(), 95, TRUEHDR_GM_SDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_q100.avif").string().c_str(), 100, TRUEHDR_GM_SDR_FIRST));
    {
        struct AvifGmExpect {
            const char* name;
            uint32_t expected_gm_w;
            uint32_t expected_gm_h;
        };
        const AvifGmExpect checks[] = {
            {"hdr_gm_sdrfirst.avif", W / 2, H / 2},
            {"hdr_gm_hdrfirst.avif", W / 2, H / 2},
            {"hdr_gm_q95.avif", W / 2, H / 2},
            {"hdr_gm_q100.avif", W, H},
        };
        for (const auto& c : checks) {
            auto b = read_bytes(tmp / c.name);
            avifDecoder* dec = avifDecoderCreate();
            dec->imageContentToDecode = AVIF_IMAGE_CONTENT_ALL;
            avifResult r = avifDecoderSetIOMemory(dec, b.data(), b.size());
            CHECK_COND(r == AVIF_RESULT_OK && avifDecoderParse(dec) == AVIF_RESULT_OK, c.name);
            CHECK_COND(avifDecoderNextImage(dec) == AVIF_RESULT_OK, "AVIF decode failed");
            CHECK_COND(dec->image->gainMap != nullptr && dec->image->gainMap->image != nullptr, "AVIF gainMap must be present");
            CHECK_COND(dec->image->yuvFormat == AVIF_PIXEL_FORMAT_YUV420, "AVIF base must be 4:2:0");
            CHECK_COND(dec->image->gainMap->image->yuvFormat == AVIF_PIXEL_FORMAT_YUV420, "AVIF gainMap must be 4:2:0");
            CHECK_COND(
                dec->image->gainMap->image->width == c.expected_gm_w &&
                dec->image->gainMap->image->height == c.expected_gm_h,
                std::string(c.name) + " unexpected gainMap dimensions");
            std::cout << "[" << c.name << "] size=" << b.size()
                      << " gm=" << dec->image->gainMap->image->width << "x" << dec->image->gainMap->image->height
                      << " baseDepth=" << dec->image->depth
                      << " baseHR=" << (double)dec->image->gainMap->baseHdrHeadroom.n / dec->image->gainMap->baseHdrHeadroom.d
                      << " altHR=" << (double)dec->image->gainMap->alternateHdrHeadroom.n / dec->image->gainMap->alternateHdrHeadroom.d << "\n";
            avifDecoderDestroy(dec);
        }
    }

    CHECK_OK(truehdr_encode_hdr_gm_heic(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_sdrfirst.heic").string().c_str(), 85, TRUEHDR_GM_SDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_heic(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_hdrfirst.heic").string().c_str(), 85, TRUEHDR_GM_HDR_FIRST));
    {
        for (const char* name : {"hdr_gm_sdrfirst.heic", "hdr_gm_hdrfirst.heic"}) {
            auto b = read_bytes(tmp / name);
            std::cout << "[" << name << "] size=" << b.size()
                      << " tmap=" << count_substr(b, "tmap")
                      << " altr=" << count_substr(b, "altr")
                      << " grid=" << count_substr(b, "grid") << "\n";
            CHECK_COND(count_substr(b, "tmap") >= 2, "HEIC GainMap must contain 'tmap' brand + item");
            CHECK_COND(count_substr(b, "altr") >= 1, "HEIC GainMap must contain 'altr' entity group");
            CHECK_COND(count_substr(b, "grid") >= 1, "HEIC GainMap must use 512x512 grid");
        }
    }

    CHECK_OK(truehdr_encode_hdr_gm_jxl(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_sdrfirst.jxl").string().c_str(), 90, TRUEHDR_GM_SDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_jxl(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_hdrfirst.jxl").string().c_str(), 90, TRUEHDR_GM_HDR_FIRST));
    {
        for (const char* name : {"hdr_gm_sdrfirst.jxl", "hdr_gm_hdrfirst.jxl"}) {
            auto b = read_bytes(tmp / name);
            std::cout << "[" << name << "] size=" << b.size()
                      << " jhgm=" << count_substr(b, "jhgm") << "\n";
            CHECK_COND(count_substr(b, "jhgm") >= 1, "JXL GainMap must contain 'jhgm' ISO 21496-1 box");
        }
    }

    // 4. OpenEXR (lj2k HTJ2K + recompress piz)
    const auto exr1 = (tmp / "hdr.exr").string();
    const auto exr2 = (tmp / "hdr_piz.exr").string();
    CHECK_OK(truehdr_encode_hdr_exr(hdr_png.c_str(), exr1.c_str(), TRUEHDR_EXR_LJ2K, 45.0f));
    CHECK_OK(truehdr_recompress_exr(exr1.c_str(), exr2.c_str(), TRUEHDR_EXR_PIZ, 45.0f));
    {
        Imf::InputFile f(exr1.c_str());
        CHECK_COND(Imf::hasWhiteLuminance(f.header()) && std::abs(Imf::whiteLuminance(f.header()) - 203.0f) < 0.01f,
                   "EXR whiteLuminance must be 203.0");
        CHECK_COND(Imf::hasChromaticities(f.header()) && std::abs(Imf::chromaticities(f.header()).red.x - 0.708f) < 0.001f,
                   "EXR chromaticities must be Rec.2020");
        std::cout << "[OpenEXR lj2k] OK (whiteLuminance=203.0, Rec.2020, recompressed to PIZ)\n";
    }

    // 5. End-to-end PNG color-space normalization checks (HLG + Display P3 PQ -> EXR; Display P3 SDR -> AVIF)
    {
        constexpr uint32_t CW = 64, CH = 64;
        // 5a. HLG (cICP 9/18) E'=0.75 -> linear Rec.2020 ~1.0 (203 nits) in EXR
        std::vector<uint16_t> hlg_img(CW * CH * 3, 49151u);
        const fs::path hlg_png = tmp / "in_hlg.png";
        const fs::path hlg_exr = tmp / "out_hlg.exr";
        CHECK_COND(write_cicp_png_rgb16(hlg_png, CW, CH, hlg_img.data(), 9, 18), "write HLG PNG");
        CHECK_OK(truehdr_encode_hdr_exr(hlg_png.string().c_str(), hlg_exr.string().c_str(), TRUEHDR_EXR_ZIP, 45.0f));
        {
            Imf::InputFile f(hlg_exr.string().c_str());
            std::vector<float> r(CW * CH), g(CW * CH), b(CW * CH);
            Imf::FrameBuffer fb;
            fb.insert("R", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(r.data()), sizeof(float), sizeof(float) * CW));
            fb.insert("G", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(g.data()), sizeof(float), sizeof(float) * CW));
            fb.insert("B", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(b.data()), sizeof(float), sizeof(float) * CW));
            f.setFrameBuffer(fb);
            f.readPixels(0, static_cast<int>(CH - 1));
            CHECK_COND(std::abs(r[0] - 1.0f) < 0.02f && std::abs(g[0] - 1.0f) < 0.02f && std::abs(b[0] - 1.0f) < 0.02f,
                       "HLG PNG -> EXR E'=0.75 must normalize to ~1.0 linear Rec.2020");
        }

        // 5b. Display P3 PQ (cICP 12/16) pure P3 red @ 203 nits -> Rec.2020 (0.754, 0.046, 0.0) in EXR
        const uint16_t pq203 = truehdr::linear_to_pq16(1.0f);
        std::vector<uint16_t> p3_hdr(CW * CH * 3, 0u);
        for (size_t i = 0; i < CW * CH; ++i) p3_hdr[3 * i + 0] = pq203;
        const fs::path p3_hdr_png = tmp / "in_p3_pq.png";
        const fs::path p3_exr = tmp / "out_p3_pq.exr";
        CHECK_COND(write_cicp_png_rgb16(p3_hdr_png, CW, CH, p3_hdr.data(), 12, 16), "write P3 PQ PNG");
        CHECK_OK(truehdr_encode_hdr_exr(p3_hdr_png.string().c_str(), p3_exr.string().c_str(), TRUEHDR_EXR_ZIP, 45.0f));
        {
            Imf::InputFile f(p3_exr.string().c_str());
            std::vector<float> r(CW * CH), g(CW * CH), b(CW * CH);
            Imf::FrameBuffer fb;
            fb.insert("R", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(r.data()), sizeof(float), sizeof(float) * CW));
            fb.insert("G", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(g.data()), sizeof(float), sizeof(float) * CW));
            fb.insert("B", Imf::Slice(Imf::FLOAT, reinterpret_cast<char*>(b.data()), sizeof(float), sizeof(float) * CW));
            f.setFrameBuffer(fb);
            f.readPixels(0, static_cast<int>(CH - 1));
            CHECK_COND(std::abs(r[0] - 0.7538f) < 0.02f && std::abs(g[0] - 0.0457f) < 0.02f,
                       "Display P3 PQ PNG -> EXR must normalize primaries to Rec.2020");
        }

        // 5c. Display P3 SDR (cICP 12/13) -> canonical sRGB AVIF (clean nclx only, converted red > 208)
        std::vector<uint8_t> p3_sdr(CW * CH * 3);
        for (size_t i = 0; i < CW * CH; ++i) {
            p3_sdr[3 * i + 0] = 200u;
            p3_sdr[3 * i + 1] = 100u;
            p3_sdr[3 * i + 2] = 100u;
        }
        const fs::path p3_sdr_png = tmp / "in_p3_sdr.png";
        const fs::path p3_sdr_avif = tmp / "out_p3_sdr.avif";
        CHECK_COND(write_cicp_png_rgb8(p3_sdr_png, CW, CH, p3_sdr.data(), 12, 13), "write P3 SDR PNG");
        CHECK_OK(truehdr_encode_sdr_avif(p3_sdr_png.string().c_str(), p3_sdr_avif.string().c_str(), 95));
        {
            auto b = read_bytes(p3_sdr_avif);
            CHECK_COND(count_substr(b, "nclx") >= 1 && count_substr(b, "prof") == 0,
                       "Normalized P3 SDR AVIF must emit clean colr(nclx) only");
            avifDecoder* dec = avifDecoderCreate();
            CHECK_COND(avifDecoderSetIOMemory(dec, b.data(), b.size()) == AVIF_RESULT_OK &&
                       avifDecoderParse(dec) == AVIF_RESULT_OK &&
                       avifDecoderNextImage(dec) == AVIF_RESULT_OK,
                       "Decode normalized P3 SDR AVIF");
            avifRGBImage rgb{};
            avifRGBImageSetDefaults(&rgb, dec->image);
            rgb.format = AVIF_RGB_FORMAT_RGB;
            rgb.depth = 8;
            CHECK_COND(avifRGBImageAllocatePixels(&rgb) == AVIF_RESULT_OK, "alloc rgb");
            CHECK_COND(avifImageYUVToRGB(dec->image, &rgb) == AVIF_RESULT_OK, "yuv2rgb");
            const uint8_t r0 = rgb.pixels[0];
            const uint8_t g0 = rgb.pixels[1];
            avifRGBImageFreePixels(&rgb);
            avifDecoderDestroy(dec);
            CHECK_COND(r0 >= 208 && g0 <= 97, "Display P3 SDR (200,100,100) must normalize toward sRGB (~215,93,97)");
        }
        std::cout << "[PNG Color Normalization E2E] HLG->Rec2020 EXR, P3-PQ->Rec2020 EXR, P3-SDR->sRGB AVIF OK\n";
    }

    std::cout << "\nALL C++23 TRUEHDRCORE CODEC CHECKS PASSED!\n";
    return 0;
}
