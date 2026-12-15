#pragma once

#include <stdint.h>

#if defined(_WIN32)
  #if defined(TRUEHDR_CORE_EXPORTS)
    #define TRUEHDR_API __declspec(dllexport)
  #else
    #define TRUEHDR_API __declspec(dllimport)
  #endif
#else
  #define TRUEHDR_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

// Error codes returned by all TrueHDRCore C API entry points.
typedef enum truehdr_status_t {
    TRUEHDR_OK = 0,
    TRUEHDR_ERR_INVALID_ARG = 1,
    TRUEHDR_ERR_IO = 2,
    TRUEHDR_ERR_DECODE = 3,
    TRUEHDR_ERR_ENCODE = 4,
    TRUEHDR_ERR_UNSUPPORTED = 5,
    TRUEHDR_ERR_INTERNAL = 6
} truehdr_status_t;

// Gain map base direction (ISO 21496-1):
//   0 = SDR-first (8-bit sRGB base + positive HDR gain map; 100% legacy compatible)
//   1 = HDR-first (Adobe-style 10/16-bit Rec.2020 PQ base + negative SDR gain map; AVIF/HEIC/JXL)
typedef enum truehdr_gm_direction_t {
    TRUEHDR_GM_SDR_FIRST = 0,
    TRUEHDR_GM_HDR_FIRST = 1
} truehdr_gm_direction_t;

// JPEG encoder backend selector (both emit strict 8-bit 4:2:0 sRGB SOF0 Baseline + optimized Huffman):
//   0 = libjpeg-turbo (default; cleanest smooth gradients / minimal banding)
//   1 = jpegli (google/jpegli; ~20-30% smaller files on textured scenes, higher banding risk on smooth gradients)
typedef enum truehdr_jpeg_encoder_t {
    TRUEHDR_JPEG_LIBJPEG_TURBO = 0,
    TRUEHDR_JPEG_JPEGLI = 1
} truehdr_jpeg_encoder_t;

// OpenEXR compression enum matching Python/UI identifiers.
typedef enum truehdr_exr_compression_t {
    TRUEHDR_EXR_NONE = 0,
    TRUEHDR_EXR_RLE = 1,
    TRUEHDR_EXR_ZIPS = 2,
    TRUEHDR_EXR_ZIP = 3,
    TRUEHDR_EXR_PIZ = 4,
    TRUEHDR_EXR_PXR24 = 5,
    TRUEHDR_EXR_B44 = 6,
    TRUEHDR_EXR_B44A = 7,
    TRUEHDR_EXR_DWAA = 8,
    TRUEHDR_EXR_DWAB = 9,
    TRUEHDR_EXR_HTJ2K256 = 10,
    TRUEHDR_EXR_HTJ2K32 = 11,
    TRUEHDR_EXR_J2K = 12,
    TRUEHDR_EXR_LJ2K = 13
} truehdr_exr_compression_t;

// Returns static version/capabilities string (UTF-8, do not free).
TRUEHDR_API const char* truehdr_get_version(void);

// Returns a bitmask of compiled capabilities (bit0=JPEG, bit1=UltraHDR, bit2=AVIF,
// bit3=HEIC, bit4=HEIC_TMAP, bit5=JXL, bit6=JXL_JHGM, bit7=EXR, bit8=PNG, bit9=JPEGLI).
TRUEHDR_API uint32_t truehdr_get_capabilities(void);

// Retrieve last error message for the calling thread (UTF-8, do not free).
TRUEHDR_API const char* truehdr_get_last_error(void);

// ---------------------------------------------------------------------------
// SDR conversion APIs (8-bit sRGB input PNG -> strict 4:2:0 JPEG/AVIF/HEIC or JXL)
// All paths are UTF-8 strings.
// ---------------------------------------------------------------------------
TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jpeg(
    const char* input_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jpeg_ex(
    const char* input_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality,
    int32_t jpeg_encoder);

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_avif(
    const char* input_png_utf8,
    const char* output_avif_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_heic(
    const char* input_png_utf8,
    const char* output_heic_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jxl(
    const char* input_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality);

// ---------------------------------------------------------------------------
// HDR PQ conversion APIs (16-bit Rec.2020 PQ PNG -> 10-bit 4:2:0 AVIF/HEIC or 16-bit JXL)
// ---------------------------------------------------------------------------
TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_avif(
    const char* input_hdr_png_utf8,
    const char* output_avif_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_heic(
    const char* input_hdr_png_utf8,
    const char* output_heic_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_jxl(
    const char* input_hdr_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality);

// ---------------------------------------------------------------------------
// HDR ISO 21496-1 Gain Map APIs (16-bit Rec.2020 PQ PNG + optional paired 8-bit SDR PNG)
// Strict 4:2:0 base and 4:2:0 gain map for JPEG/AVIF/HEIC; native XYB for JXL.
// input_sdr_png_utf8 may be NULL or empty to trigger deterministic BT.709/sRGB tone-mapping.
// ---------------------------------------------------------------------------
TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jpeg(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jpeg_ex(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality,
    int32_t jpeg_encoder);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_avif(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_avif_utf8,
    int32_t quality,
    int32_t gm_direction);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_heic(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_heic_utf8,
    int32_t quality,
    int32_t gm_direction);

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jxl(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality,
    int32_t gm_direction);

// ---------------------------------------------------------------------------
// OpenEXR APIs (HDR linear 16-bit half-float Rec.2020, whiteLuminance = 203.0)
// ---------------------------------------------------------------------------
TRUEHDR_API truehdr_status_t truehdr_encode_hdr_exr(
    const char* input_hdr_png_utf8,
    const char* output_exr_utf8,
    int32_t compression,
    float dwa_level);

TRUEHDR_API truehdr_status_t truehdr_recompress_exr(
    const char* input_exr_utf8,
    const char* output_exr_utf8,
    int32_t compression,
    float dwa_level);

// ---------------------------------------------------------------------------
// High-throughput batch-in-RAM helper: load PNG once and encode all requested
// targets for a single image without re-reading/re-decoding PNG from disk!
// Pass NULL or "" for any output path you do not wish to generate.
// ---------------------------------------------------------------------------
typedef struct truehdr_hdr_job_t {
    const char* input_hdr_png_utf8;
    const char* input_sdr_png_utf8;  // optional paired SDR PNG (NULL or "" = auto tonemap)

    const char* out_pq_avif_utf8;
    const char* out_pq_heic_utf8;
    const char* out_pq_jxl_utf8;

    const char* out_gm_jpeg_utf8;
    const char* out_gm_avif_utf8;
    const char* out_gm_heic_utf8;
    const char* out_gm_jxl_utf8;

    const char* out_exr_utf8;

    int32_t quality_jpeg;
    int32_t quality_avif;
    int32_t quality_heic;
    int32_t quality_jxl;
    int32_t gm_direction;            // truehdr_gm_direction_t
    int32_t exr_compression;         // truehdr_exr_compression_t
    float exr_dwa_level;
} truehdr_hdr_job_t;

typedef struct truehdr_sdr_job_t {
    const char* input_sdr_png_utf8;
    const char* out_jpeg_utf8;
    const char* out_avif_utf8;
    const char* out_heic_utf8;
    const char* out_jxl_utf8;

    int32_t quality_jpeg;
    int32_t quality_avif;
    int32_t quality_heic;
    int32_t quality_jxl;
} truehdr_sdr_job_t;

// Writes a synthetic PNG (8-bit or 16-bit RGB) for tests/diagnostics.
TRUEHDR_API truehdr_status_t truehdr_write_png_rgb8(
    const char* output_png_utf8,
    uint32_t width,
    uint32_t height,
    const uint8_t* rgb_data);

TRUEHDR_API truehdr_status_t truehdr_write_png_rgb16(
    const char* output_png_utf8,
    uint32_t width,
    uint32_t height,
    const uint16_t* rgb_data);

#ifdef __cplusplus
}
#endif
