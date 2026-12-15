#include "common.hpp"
#include "truehdr_core.h"

#include <exception>
#include <string>

namespace {

thread_local std::string g_last_error;

void set_error(const std::string& msg) {
    g_last_error = msg;
}

void clear_error() {
    g_last_error.clear();
}

template <typename Fn>
truehdr_status_t run_guarded(Fn&& fn) {
    clear_error();
    try {
        fn();
        return TRUEHDR_OK;
    } catch (const std::invalid_argument& e) {
        set_error(e.what());
        return TRUEHDR_ERR_INVALID_ARG;
    } catch (const std::exception& e) {
        set_error(e.what());
        return TRUEHDR_ERR_ENCODE;
    } catch (...) {
        set_error("Unknown native C++ exception");
        return TRUEHDR_ERR_INTERNAL;
    }
}

bool non_empty(const char* s) {
    return s != nullptr && s[0] != '\0';
}

}  // namespace

extern "C" {

TRUEHDR_API const char* truehdr_get_version(void) {
    return "TrueHDRCore 1.1.1 (C++23 | libpng 1.6.59 | libjpeg-turbo 3.2.1 | jpegli 0.12 | libultrahdr 2.0.2 | "
           "libavif 1.4.2 | libheif 1.23.7+tmap+Main10 | x265 4.3 8+10bit | libjxl 0.13.0+jhgm | "
           "OpenEXR 3.5.5+HTJ2K | lcms2 2.19.1)";
}

TRUEHDR_API uint32_t truehdr_get_capabilities(void) {
    // bit0=JPEG, bit1=UltraHDR, bit2=AVIF, bit3=HEIC, bit4=HEIC_TMAP,
    // bit5=JXL, bit6=JXL_JHGM, bit7=EXR, bit8=PNG, bit9=JPEGLI
    return 0x3FFu;
}

TRUEHDR_API const char* truehdr_get_last_error(void) {
    return g_last_error.c_str();
}

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jpeg(
    const char* input_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality) {
    return truehdr_encode_sdr_jpeg_ex(
        input_png_utf8, output_jpg_utf8, quality, TRUEHDR_JPEG_LIBJPEG_TURBO);
}

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jpeg_ex(
    const char* input_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality,
    int32_t jpeg_encoder) {
    if (!non_empty(input_png_utf8) || !non_empty(output_jpg_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto img = truehdr::load_png_rgb8(truehdr::utf8_to_path(input_png_utf8));
        auto enc = jpeg_encoder == TRUEHDR_JPEG_JPEGLI ? TRUEHDR_JPEG_JPEGLI : TRUEHDR_JPEG_LIBJPEG_TURBO;
        truehdr::encode_sdr_jpeg_file(img, truehdr::utf8_to_path(output_jpg_utf8), quality, enc);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_avif(
    const char* input_png_utf8,
    const char* output_avif_utf8,
    int32_t quality) {
    if (!non_empty(input_png_utf8) || !non_empty(output_avif_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto img = truehdr::load_png_rgb8(truehdr::utf8_to_path(input_png_utf8));
        truehdr::encode_sdr_avif_file(img, truehdr::utf8_to_path(output_avif_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_heic(
    const char* input_png_utf8,
    const char* output_heic_utf8,
    int32_t quality) {
    if (!non_empty(input_png_utf8) || !non_empty(output_heic_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto img = truehdr::load_png_rgb8(truehdr::utf8_to_path(input_png_utf8));
        truehdr::encode_sdr_heic_file(img, truehdr::utf8_to_path(output_heic_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_sdr_jxl(
    const char* input_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality) {
    if (!non_empty(input_png_utf8) || !non_empty(output_jxl_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto img = truehdr::load_png_rgb8(truehdr::utf8_to_path(input_png_utf8));
        truehdr::encode_sdr_jxl_file(img, truehdr::utf8_to_path(output_jxl_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_avif(
    const char* input_hdr_png_utf8,
    const char* output_avif_utf8,
    int32_t quality) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_avif_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::encode_hdr_pq_avif_file(hdr, truehdr::utf8_to_path(output_avif_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_heic(
    const char* input_hdr_png_utf8,
    const char* output_heic_utf8,
    int32_t quality) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_heic_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::encode_hdr_pq_heic_file(hdr, truehdr::utf8_to_path(output_heic_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_pq_jxl(
    const char* input_hdr_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_jxl_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::encode_hdr_pq_jxl_file(hdr, truehdr::utf8_to_path(output_jxl_utf8), quality);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jpeg(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality) {
    return truehdr_encode_hdr_gm_jpeg_ex(
        input_hdr_png_utf8, input_sdr_png_utf8, output_jpg_utf8, quality, TRUEHDR_JPEG_LIBJPEG_TURBO);
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jpeg_ex(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jpg_utf8,
    int32_t quality,
    int32_t jpeg_encoder) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_jpg_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::ImageRGB8 sdr;
        const truehdr::ImageRGB8* sdr_ptr = nullptr;
        if (non_empty(input_sdr_png_utf8)) {
            auto p = truehdr::utf8_to_path(input_sdr_png_utf8);
            if (std::filesystem::is_regular_file(p)) {
                sdr = truehdr::load_png_rgb8(p);
                sdr_ptr = &sdr;
            }
        }
        auto enc = jpeg_encoder == TRUEHDR_JPEG_JPEGLI ? TRUEHDR_JPEG_JPEGLI : TRUEHDR_JPEG_LIBJPEG_TURBO;
        truehdr::encode_hdr_gm_jpeg_file(hdr, sdr_ptr, truehdr::utf8_to_path(output_jpg_utf8), quality, enc);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_avif(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_avif_utf8,
    int32_t quality,
    int32_t gm_direction) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_avif_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::ImageRGB8 sdr;
        const truehdr::ImageRGB8* sdr_ptr = nullptr;
        if (non_empty(input_sdr_png_utf8)) {
            auto p = truehdr::utf8_to_path(input_sdr_png_utf8);
            if (std::filesystem::is_regular_file(p)) {
                sdr = truehdr::load_png_rgb8(p);
                sdr_ptr = &sdr;
            }
        }
        auto dir = gm_direction == TRUEHDR_GM_HDR_FIRST ? TRUEHDR_GM_HDR_FIRST : TRUEHDR_GM_SDR_FIRST;
        truehdr::encode_hdr_gm_avif_file(hdr, sdr_ptr, truehdr::utf8_to_path(output_avif_utf8), quality, dir);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_heic(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_heic_utf8,
    int32_t quality,
    int32_t gm_direction) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_heic_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::ImageRGB8 sdr;
        const truehdr::ImageRGB8* sdr_ptr = nullptr;
        if (non_empty(input_sdr_png_utf8)) {
            auto p = truehdr::utf8_to_path(input_sdr_png_utf8);
            if (std::filesystem::is_regular_file(p)) {
                sdr = truehdr::load_png_rgb8(p);
                sdr_ptr = &sdr;
            }
        }
        auto dir = gm_direction == TRUEHDR_GM_HDR_FIRST ? TRUEHDR_GM_HDR_FIRST : TRUEHDR_GM_SDR_FIRST;
        truehdr::encode_hdr_gm_heic_file(hdr, sdr_ptr, truehdr::utf8_to_path(output_heic_utf8), quality, dir);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_gm_jxl(
    const char* input_hdr_png_utf8,
    const char* input_sdr_png_utf8,
    const char* output_jxl_utf8,
    int32_t quality,
    int32_t gm_direction) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_jxl_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::ImageRGB8 sdr;
        const truehdr::ImageRGB8* sdr_ptr = nullptr;
        if (non_empty(input_sdr_png_utf8)) {
            auto p = truehdr::utf8_to_path(input_sdr_png_utf8);
            if (std::filesystem::is_regular_file(p)) {
                sdr = truehdr::load_png_rgb8(p);
                sdr_ptr = &sdr;
            }
        }
        auto dir = gm_direction == TRUEHDR_GM_HDR_FIRST ? TRUEHDR_GM_HDR_FIRST : TRUEHDR_GM_SDR_FIRST;
        truehdr::encode_hdr_gm_jxl_file(hdr, sdr_ptr, truehdr::utf8_to_path(output_jxl_utf8), quality, dir);
    });
}

TRUEHDR_API truehdr_status_t truehdr_encode_hdr_exr(
    const char* input_hdr_png_utf8,
    const char* output_exr_utf8,
    int32_t compression,
    float dwa_level) {
    if (!non_empty(input_hdr_png_utf8) || !non_empty(output_exr_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        auto hdr = truehdr::load_png_rgb16(truehdr::utf8_to_path(input_hdr_png_utf8));
        truehdr::encode_hdr_exr_file(
            hdr, truehdr::utf8_to_path(output_exr_utf8),
            static_cast<truehdr_exr_compression_t>(compression), dwa_level);
    });
}

TRUEHDR_API truehdr_status_t truehdr_recompress_exr(
    const char* input_exr_utf8,
    const char* output_exr_utf8,
    int32_t compression,
    float dwa_level) {
    if (!non_empty(input_exr_utf8) || !non_empty(output_exr_utf8)) {
        set_error("Null or empty path");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        truehdr::recompress_exr_file(
            truehdr::utf8_to_path(input_exr_utf8),
            truehdr::utf8_to_path(output_exr_utf8),
            static_cast<truehdr_exr_compression_t>(compression),
            dwa_level);
    });
}

TRUEHDR_API truehdr_status_t truehdr_write_png_rgb8(
    const char* output_png_utf8,
    uint32_t width,
    uint32_t height,
    const uint8_t* rgb_data) {
    if (!non_empty(output_png_utf8) || !rgb_data || width == 0 || height == 0) {
        set_error("Invalid arguments to truehdr_write_png_rgb8");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        truehdr::save_png_rgb8(truehdr::utf8_to_path(output_png_utf8), width, height, rgb_data);
    });
}

TRUEHDR_API truehdr_status_t truehdr_write_png_rgb16(
    const char* output_png_utf8,
    uint32_t width,
    uint32_t height,
    const uint16_t* rgb_data) {
    if (!non_empty(output_png_utf8) || !rgb_data || width == 0 || height == 0) {
        set_error("Invalid arguments to truehdr_write_png_rgb16");
        return TRUEHDR_ERR_INVALID_ARG;
    }
    return run_guarded([&] {
        truehdr::save_png_rgb16(truehdr::utf8_to_path(output_png_utf8), width, height, rgb_data);
    });
}

}  // extern "C"
