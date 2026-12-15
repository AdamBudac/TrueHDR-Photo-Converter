#pragma once

#include "truehdr_core.h"

#include <cstdint>
#include <filesystem>
#include <fstream>
#include <stdexcept>
#include <string>
#include <thread>
#include <vector>

namespace truehdr {

struct ImageMetadata {
    std::vector<uint8_t> icc;
    std::vector<uint8_t> exif;  // raw TIFF payload (no "Exif\0\0" prefix)
    std::vector<uint8_t> xmp;   // UTF-8 XML payload

    // Parsed PNG color-space signals (normalized to canonical sRGB / Rec.2020 PQ on load)
    bool has_cicp = false;
    uint8_t cicp_primaries = 2;   // ITU-T H.273 (1=BT.709, 9=BT.2020, 12=Display P3)
    uint8_t cicp_transfer = 2;    // ITU-T H.273 (13=sRGB, 16=PQ, 18=HLG)
    uint8_t cicp_matrix = 0;      // 0 = RGB identity
    uint8_t cicp_full_range = 1;
    bool has_srgb_chunk = false;
    bool has_gama = false;
    double file_gamma = 0.0;
    bool has_chrm = false;
    double chrm_wx = 0.0;
    double chrm_wy = 0.0;
    double chrm_rx = 0.0;
    double chrm_ry = 0.0;
    double chrm_gx = 0.0;
    double chrm_gy = 0.0;
    double chrm_bx = 0.0;
    double chrm_by = 0.0;
    std::string icc_name;
};

struct ImageRGB8 {
    uint32_t width = 0;
    uint32_t height = 0;
    std::vector<uint8_t> pixels;  // interleaved RGB, size = width * height * 3
    ImageMetadata meta;
};

struct ImageRGB16 {
    uint32_t width = 0;
    uint32_t height = 0;
    std::vector<uint16_t> pixels;  // interleaved RGB, size = width * height * 3
    ImageMetadata meta;
};

struct YUV420Image8 {
    uint32_t width = 0;
    uint32_t height = 0;
    uint32_t uv_width = 0;
    uint32_t uv_height = 0;
    std::vector<uint8_t> y;
    std::vector<uint8_t> u;
    std::vector<uint8_t> v;
};

struct YUV420Image10 {
    uint32_t width = 0;
    uint32_t height = 0;
    uint32_t uv_width = 0;
    uint32_t uv_height = 0;
    std::vector<uint16_t> y;
    std::vector<uint16_t> u;
    std::vector<uint16_t> v;
};

inline std::filesystem::path utf8_to_path(const char* utf8) {
    if (!utf8 || !*utf8) {
        return {};
    }
    return std::filesystem::path(std::u8string(
        reinterpret_cast<const char8_t*>(utf8)));
}

inline int hardware_threads() {
    unsigned int n = std::thread::hardware_concurrency();
    return n > 0 ? static_cast<int>(n) : 4;
}

inline void write_file_bytes(const std::filesystem::path& path, const uint8_t* data, size_t size) {
    if (path.has_parent_path()) {
        std::filesystem::create_directories(path.parent_path());
    }
    std::ofstream ofs(path, std::ios::binary | std::ios::trunc);
    if (!ofs) {
        throw std::runtime_error("Failed to open output file for writing: " + path.string());
    }
    if (size > 0) {
        ofs.write(reinterpret_cast<const char*>(data), static_cast<std::streamsize>(size));
    }
    if (!ofs.good()) {
        throw std::runtime_error("Failed to write output file: " + path.string());
    }
}

inline void write_file_bytes(const std::filesystem::path& path, const std::vector<uint8_t>& buf) {
    write_file_bytes(path, buf.data(), buf.size());
}

// Forward declarations of internal codec functions
ImageRGB8 load_png_rgb8(const std::filesystem::path& path);
ImageRGB16 load_png_rgb16(const std::filesystem::path& path);
void save_png_rgb8(const std::filesystem::path& path, uint32_t width, uint32_t height, const uint8_t* rgb);
void save_png_rgb16(const std::filesystem::path& path, uint32_t width, uint32_t height, const uint16_t* rgb);

std::vector<uint8_t> encode_jpeg_420_bytes(
    const ImageRGB8& img,
    int quality,
    const std::vector<uint8_t>* override_icc = nullptr,
    bool write_exif_xmp = true,
    truehdr_jpeg_encoder_t encoder = TRUEHDR_JPEG_LIBJPEG_TURBO);
ImageRGB8 decode_jpeg_rgb8(const uint8_t* data, size_t size);

void encode_sdr_jpeg_file(
    const ImageRGB8& sdr,
    const std::filesystem::path& out,
    int quality,
    truehdr_jpeg_encoder_t encoder = TRUEHDR_JPEG_LIBJPEG_TURBO);
void encode_hdr_gm_jpeg_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_jpeg_encoder_t encoder = TRUEHDR_JPEG_LIBJPEG_TURBO);

void encode_sdr_avif_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality);
void encode_hdr_pq_avif_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality);
void encode_hdr_gm_avif_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_gm_direction_t direction);

void encode_sdr_heic_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality);
void encode_hdr_pq_heic_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality);
void encode_hdr_gm_heic_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_gm_direction_t direction);

void encode_sdr_jxl_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality);
void encode_hdr_pq_jxl_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality);
void encode_hdr_gm_jxl_file(
    const ImageRGB16& hdr,
    const ImageRGB8* sdr_opt,
    const std::filesystem::path& out,
    int quality,
    truehdr_gm_direction_t direction);

void encode_hdr_exr_file(
    const ImageRGB16& hdr,
    const std::filesystem::path& out,
    truehdr_exr_compression_t compression,
    float dwa_level);
void recompress_exr_file(
    const std::filesystem::path& input_exr,
    const std::filesystem::path& out_exr,
    truehdr_exr_compression_t compression,
    float dwa_level);

}  // namespace truehdr
