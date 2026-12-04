#include "truehdr_core.h"

#include <avif/avif.h>
#include <libheif/heif.h>
#include <OpenEXR/ImfInputFile.h>
#include <OpenEXR/ImfStandardAttributes.h>

#include <algorithm>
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

    // 1. SDR outputs (4 codecs)
    CHECK_OK(truehdr_encode_sdr_jpeg(sdr_png.c_str(), (tmp / "sdr.jpg").string().c_str(), 95));
    CHECK_OK(truehdr_encode_sdr_avif(sdr_png.c_str(), (tmp / "sdr.avif").string().c_str(), 85));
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
    CHECK_OK(truehdr_encode_hdr_gm_jpeg(hdr_png.c_str(), nullptr, (tmp / "hdr_gm_auto.jpg").string().c_str(), 95));
    {
        auto b = read_bytes(tmp / "hdr_gm.jpg");
        size_t iso_cnt = count_substr(b, "urn:iso:std:iso:ts:21496:-1");
        std::cout << "[Ultra HDR JPEG] size=" << b.size() << " ISO_APP2_total=" << iso_cnt << "\n";
        CHECK_COND(iso_cnt == 2, "Ultra HDR JPEG must have exactly 1 ISO APP2 in primary + 1 in gainmap (total=2)");
    }

    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_sdrfirst.avif").string().c_str(), 85, TRUEHDR_GM_SDR_FIRST));
    CHECK_OK(truehdr_encode_hdr_gm_avif(hdr_png.c_str(), sdr_png.c_str(), (tmp / "hdr_gm_hdrfirst.avif").string().c_str(), 85, TRUEHDR_GM_HDR_FIRST));
    {
        for (const char* name : {"hdr_gm_sdrfirst.avif", "hdr_gm_hdrfirst.avif"}) {
            auto b = read_bytes(tmp / name);
            avifDecoder* dec = avifDecoderCreate();
            dec->imageContentToDecode = AVIF_IMAGE_CONTENT_ALL;
            avifResult r = avifDecoderSetIOMemory(dec, b.data(), b.size());
            CHECK_COND(r == AVIF_RESULT_OK && avifDecoderParse(dec) == AVIF_RESULT_OK, name);
            CHECK_COND(avifDecoderNextImage(dec) == AVIF_RESULT_OK, "AVIF decode failed");
            CHECK_COND(dec->image->gainMap != nullptr && dec->image->gainMap->image != nullptr, "AVIF gainMap must be present");
            CHECK_COND(dec->image->yuvFormat == AVIF_PIXEL_FORMAT_YUV420, "AVIF base must be 4:2:0");
            CHECK_COND(dec->image->gainMap->image->yuvFormat == AVIF_PIXEL_FORMAT_YUV420, "AVIF gainMap must be 4:2:0");
            std::cout << "[" << name << "] size=" << b.size()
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

    std::cout << "\nALL C++23 TRUEHDRCORE CODEC CHECKS PASSED!\n";
    return 0;
}
