#include "color_math.hpp"
#include "common.hpp"
#include "iso21496.hpp"

#include <libheif/heif.h>

#include <algorithm>
#include <cmath>
#include <cstring>
#include <stdexcept>
#include <vector>

namespace truehdr {

namespace {

inline constexpr uint32_t kHeicGridTileSize = 512;

void check_heif(const heif_error& err, const char* step) {
    if (err.code != heif_error_Ok) {
        throw std::runtime_error(
            std::string("libheif ") + step + " failed: " + (err.message ? err.message : "unknown"));
    }
}

struct HeifCtxGuard {
    heif_context* ctx = nullptr;
    explicit HeifCtxGuard(heif_context* c) : ctx(c) {}
    ~HeifCtxGuard() {
        if (ctx) heif_context_free(ctx);
    }
};

struct HeifEncGuard {
    heif_encoder* enc = nullptr;
    explicit HeifEncGuard(heif_encoder* e) : enc(e) {}
    ~HeifEncGuard() {
        if (enc) heif_encoder_release(enc);
    }
};

struct HeifHandleGuard {
    heif_image_handle* h = nullptr;
    explicit HeifHandleGuard(heif_image_handle* handle = nullptr) : h(handle) {}
    ~HeifHandleGuard() {
        if (h) heif_image_handle_release(h);
    }
};

struct HeifImgGuard {
    heif_image* img = nullptr;
    explicit HeifImgGuard(heif_image* i = nullptr) : img(i) {}
    ~HeifImgGuard() {
        if (img) heif_image_release(img);
    }
};

heif_color_profile_nclx make_nclx(uint16_t primaries, uint16_t transfer, uint16_t matrix, uint8_t full_range) {
    heif_color_profile_nclx nclx{};
    nclx.version = 1;
    nclx.color_primaries = static_cast<heif_color_primaries>(primaries);
    nclx.transfer_characteristics = static_cast<heif_transfer_characteristics>(transfer);
    nclx.matrix_coefficients = static_cast<heif_matrix_coefficients>(matrix);
    nclx.full_range_flag = full_range;
    return nclx;
}

heif_encoder* create_x265_encoder(heif_context* ctx, int quality) {
    heif_encoder* enc = nullptr;
    check_heif(heif_context_get_encoder_for_format(ctx, heif_compression_HEVC, &enc), "get_hevc_encoder");
    check_heif(heif_encoder_set_lossy_quality(enc, std::clamp(quality, 0, 100)), "set_quality");
    (void)heif_encoder_set_parameter_string(enc, "chroma", "420");
    (void)heif_encoder_set_parameter_string(enc, "preset", "slow");
    (void)heif_encoder_set_parameter_string(enc, "tune", "ssim");
    (void)heif_encoder_set_parameter_integer(enc, "complexity", 80);
    return enc;
}

// Create a padded 8-bit 4:2:0 tile image (copying edge pixels cleanly on border tiles)
heif_image* extract_tile_yuv8(
    const YUV420Image8& src,
    uint32_t x0,
    uint32_t y0,
    uint32_t tile_w,
    uint32_t tile_h,
    const heif_color_profile_nclx& nclx) {
    heif_image* img = nullptr;
    check_heif(heif_image_create(tile_w, tile_h, heif_colorspace_YCbCr, heif_chroma_420, &img), "create_tile_yuv8");
    HeifImgGuard guard(img);
    check_heif(heif_image_add_plane(img, heif_channel_Y, tile_w, tile_h, 8), "add_Y8");
    check_heif(heif_image_add_plane(img, heif_channel_Cb, (tile_w + 1) / 2, (tile_h + 1) / 2, 8), "add_Cb8");
    check_heif(heif_image_add_plane(img, heif_channel_Cr, (tile_w + 1) / 2, (tile_h + 1) / 2, 8), "add_Cr8");
    check_heif(heif_image_set_nclx_color_profile(img, &nclx), "set_nclx8");

    int sy = 0, su = 0, sv = 0;
    uint8_t* py = heif_image_get_plane(img, heif_channel_Y, &sy);
    uint8_t* pu = heif_image_get_plane(img, heif_channel_Cb, &su);
    uint8_t* pv = heif_image_get_plane(img, heif_channel_Cr, &sv);

    for (uint32_t r = 0; r < tile_h; ++r) {
        const uint32_t src_r = std::min(y0 + r, src.height - 1);
        uint8_t* dst_row = py + static_cast<size_t>(r) * sy;
        const uint8_t* src_row = src.y.data() + static_cast<size_t>(src_r) * src.width;
        const uint32_t copy_w = (x0 < src.width) ? std::min(tile_w, src.width - x0) : 0;
        if (copy_w > 0) std::memcpy(dst_row, src_row + x0, copy_w);
        if (copy_w < tile_w) {
            uint8_t edge = src_row[src.width - 1];
            std::memset(dst_row + copy_w, edge, tile_w - copy_w);
        }
    }

    const uint32_t uv_tw = (tile_w + 1) / 2;
    const uint32_t uv_th = (tile_h + 1) / 2;
    const uint32_t ux0 = x0 / 2;
    const uint32_t uy0 = y0 / 2;
    for (uint32_t r = 0; r < uv_th; ++r) {
        const uint32_t src_r = std::min(uy0 + r, src.uv_height - 1);
        uint8_t* du = pu + static_cast<size_t>(r) * su;
        uint8_t* dv = pv + static_cast<size_t>(r) * sv;
        const uint8_t* su_row = src.u.data() + static_cast<size_t>(src_r) * src.uv_width;
        const uint8_t* sv_row = src.v.data() + static_cast<size_t>(src_r) * src.uv_width;
        const uint32_t copy_w = (ux0 < src.uv_width) ? std::min(uv_tw, src.uv_width - ux0) : 0;
        if (copy_w > 0) {
            std::memcpy(du, su_row + ux0, copy_w);
            std::memcpy(dv, sv_row + ux0, copy_w);
        }
        if (copy_w < uv_tw) {
            std::memset(du + copy_w, su_row[src.uv_width - 1], uv_tw - copy_w);
            std::memset(dv + copy_w, sv_row[src.uv_width - 1], uv_tw - copy_w);
        }
    }

    heif_image* res = guard.img;
    guard.img = nullptr;
    return res;
}

// Create a padded 10-bit 4:2:0 tile image (BT.2020 NCL limited range)
heif_image* extract_tile_yuv10(
    const YUV420Image10& src,
    uint32_t x0,
    uint32_t y0,
    uint32_t tile_w,
    uint32_t tile_h,
    const heif_color_profile_nclx& nclx) {
    heif_image* img = nullptr;
    check_heif(heif_image_create(tile_w, tile_h, heif_colorspace_YCbCr, heif_chroma_420, &img), "create_tile_yuv10");
    HeifImgGuard guard(img);
    check_heif(heif_image_add_plane(img, heif_channel_Y, tile_w, tile_h, 10), "add_Y10");
    check_heif(heif_image_add_plane(img, heif_channel_Cb, (tile_w + 1) / 2, (tile_h + 1) / 2, 10), "add_Cb10");
    check_heif(heif_image_add_plane(img, heif_channel_Cr, (tile_w + 1) / 2, (tile_h + 1) / 2, 10), "add_Cr10");
    check_heif(heif_image_set_nclx_color_profile(img, &nclx), "set_nclx10");

    int sy = 0, su = 0, sv = 0;
    uint8_t* py = heif_image_get_plane(img, heif_channel_Y, &sy);
    uint8_t* pu = heif_image_get_plane(img, heif_channel_Cb, &su);
    uint8_t* pv = heif_image_get_plane(img, heif_channel_Cr, &sv);

    for (uint32_t r = 0; r < tile_h; ++r) {
        const uint32_t src_r = std::min(y0 + r, src.height - 1);
        auto* dst_row = reinterpret_cast<uint16_t*>(py + static_cast<size_t>(r) * sy);
        const uint16_t* src_row = src.y.data() + static_cast<size_t>(src_r) * src.width;
        const uint32_t copy_w = (x0 < src.width) ? std::min(tile_w, src.width - x0) : 0;
        if (copy_w > 0) std::memcpy(dst_row, src_row + x0, copy_w * sizeof(uint16_t));
        if (copy_w < tile_w) {
            uint16_t edge = src_row[src.width - 1];
            std::fill(dst_row + copy_w, dst_row + tile_w, edge);
        }
    }

    const uint32_t uv_tw = (tile_w + 1) / 2;
    const uint32_t uv_th = (tile_h + 1) / 2;
    const uint32_t ux0 = x0 / 2;
    const uint32_t uy0 = y0 / 2;
    for (uint32_t r = 0; r < uv_th; ++r) {
        const uint32_t src_r = std::min(uy0 + r, src.uv_height - 1);
        auto* du = reinterpret_cast<uint16_t*>(pu + static_cast<size_t>(r) * su);
        auto* dv = reinterpret_cast<uint16_t*>(pv + static_cast<size_t>(r) * sv);
        const uint16_t* su_row = src.u.data() + static_cast<size_t>(src_r) * src.uv_width;
        const uint16_t* sv_row = src.v.data() + static_cast<size_t>(src_r) * src.uv_width;
        const uint32_t copy_w = (ux0 < src.uv_width) ? std::min(uv_tw, src.uv_width - ux0) : 0;
        if (copy_w > 0) {
            std::memcpy(du, su_row + ux0, copy_w * sizeof(uint16_t));
            std::memcpy(dv, sv_row + ux0, copy_w * sizeof(uint16_t));
        }
        if (copy_w < uv_tw) {
            std::fill(du + copy_w, du + uv_tw, su_row[src.uv_width - 1]);
            std::fill(dv + copy_w, dv + uv_tw, sv_row[src.uv_width - 1]);
        }
    }

    heif_image* res = guard.img;
    guard.img = nullptr;
    return res;
}

heif_image_handle* encode_yuv8_into_context(
    heif_context* ctx,
    heif_encoder* enc,
    const YUV420Image8& yuv,
    const heif_color_profile_nclx& nclx,
    bool allow_grid) {
    heif_encoding_options* opts = heif_encoding_options_alloc();
    opts->save_alpha_channel = 0;
    opts->output_nclx_profile = const_cast<heif_color_profile_nclx*>(&nclx);

    struct OptGuard {
        heif_encoding_options* o;
        ~OptGuard() { heif_encoding_options_free(o); }
    } og{opts};

    heif_image_handle* handle = nullptr;
    const bool use_grid = allow_grid && (yuv.width > kHeicGridTileSize || yuv.height > kHeicGridTileSize);
    if (use_grid) {
        const uint32_t cols = (yuv.width + kHeicGridTileSize - 1) / kHeicGridTileSize;
        const uint32_t rows = (yuv.height + kHeicGridTileSize - 1) / kHeicGridTileSize;
        check_heif(
            heif_context_add_grid_image(ctx, yuv.width, yuv.height, cols, rows, opts, &handle),
            "add_grid_image_8");
        HeifHandleGuard hg(handle);
        for (uint32_t r = 0; r < rows; ++r) {
            for (uint32_t c = 0; c < cols; ++c) {
                HeifImgGuard tile(extract_tile_yuv8(
                    yuv, c * kHeicGridTileSize, r * kHeicGridTileSize,
                    kHeicGridTileSize, kHeicGridTileSize, nclx));
                check_heif(
                    heif_context_add_image_tile(ctx, handle, c, r, tile.img, enc),
                    "add_image_tile_8");
            }
        }
        hg.h = nullptr;
        return handle;
    }

    HeifImgGuard full(extract_tile_yuv8(yuv, 0, 0, yuv.width, yuv.height, nclx));
    check_heif(heif_context_encode_image(ctx, full.img, enc, opts, &handle), "encode_image_8");
    return handle;
}

heif_image_handle* encode_yuv10_into_context(
    heif_context* ctx,
    heif_encoder* enc,
    const YUV420Image10& yuv,
    const heif_color_profile_nclx& nclx,
    bool allow_grid) {
    heif_encoding_options* opts = heif_encoding_options_alloc();
    opts->save_alpha_channel = 0;
    opts->output_nclx_profile = const_cast<heif_color_profile_nclx*>(&nclx);

    struct OptGuard {
        heif_encoding_options* o;
        ~OptGuard() { heif_encoding_options_free(o); }
    } og{opts};

    heif_image_handle* handle = nullptr;
    const bool use_grid = allow_grid && (yuv.width > kHeicGridTileSize || yuv.height > kHeicGridTileSize);
    if (use_grid) {
        const uint32_t cols = (yuv.width + kHeicGridTileSize - 1) / kHeicGridTileSize;
        const uint32_t rows = (yuv.height + kHeicGridTileSize - 1) / kHeicGridTileSize;
        check_heif(
            heif_context_add_grid_image(ctx, yuv.width, yuv.height, cols, rows, opts, &handle),
            "add_grid_image_10");
        HeifHandleGuard hg(handle);
        for (uint32_t r = 0; r < rows; ++r) {
            for (uint32_t c = 0; c < cols; ++c) {
                HeifImgGuard tile(extract_tile_yuv10(
                    yuv, c * kHeicGridTileSize, r * kHeicGridTileSize,
                    kHeicGridTileSize, kHeicGridTileSize, nclx));
                check_heif(
                    heif_context_add_image_tile(ctx, handle, c, r, tile.img, enc),
                    "add_image_tile_10");
            }
        }
        hg.h = nullptr;
        return handle;
    }

    HeifImgGuard full(extract_tile_yuv10(yuv, 0, 0, yuv.width, yuv.height, nclx));
    check_heif(heif_context_encode_image(ctx, full.img, enc, opts, &handle), "encode_image_10");
    return handle;
}

void attach_heif_exif_xmp(heif_context* ctx, heif_image_handle* handle, const ImageMetadata& meta) {
    if (!meta.exif.empty()) {
        // libheif expects raw TIFF bytes without the 4-byte TIFF header offset (libheif prepends it)
        (void)heif_context_add_exif_metadata(
            ctx, handle, meta.exif.data(), static_cast<int>(meta.exif.size()));
    }
    if (!meta.xmp.empty()) {
        (void)heif_context_add_XMP_metadata(
            ctx, handle, meta.xmp.data(), static_cast<int>(meta.xmp.size()));
    }
}

void write_heif_context_to_file(heif_context* ctx, const std::filesystem::path& out) {
    struct MemBuf {
        std::vector<uint8_t> data;
    } mem;

    heif_writer writer{};
    writer.writer_api_version = 1;
    writer.write = [](heif_context*, const void* data, size_t size, void* userdata) -> heif_error {
        auto* m = static_cast<MemBuf*>(userdata);
        const auto* bytes = static_cast<const uint8_t*>(data);
        m->data.insert(m->data.end(), bytes, bytes + size);
        return heif_error{heif_error_Ok, heif_suberror_Unspecified, ""};
    };

    check_heif(heif_context_write(ctx, &writer, &mem), "write");
    write_file_bytes(out, mem.data);
}

}  // namespace

void encode_sdr_heic_file(const ImageRGB8& sdr, const std::filesystem::path& out, int quality) {
    // Exact float32 BT.709 RGB->YUV 4:2:0 (eliminates libheif BT.601 orange shift!)
    const YUV420Image8 yuv = rgb8_to_yuv420_bt709_full(sdr);
    const heif_color_profile_nclx nclx = make_nclx(1, 13, 1, 1);

    HeifCtxGuard cg(heif_context_alloc());
    HeifEncGuard eg(create_x265_encoder(cg.ctx, quality));
    HeifHandleGuard hg(encode_yuv8_into_context(cg.ctx, eg.enc, yuv, nclx, true));
    check_heif(heif_context_set_primary_image(cg.ctx, hg.h), "set_primary_sdr");
    attach_heif_exif_xmp(cg.ctx, hg.h, sdr.meta);
    write_heif_context_to_file(cg.ctx, out);
}

void encode_hdr_pq_heic_file(const ImageRGB16& hdr, const std::filesystem::path& out, int quality) {
    // Exact float32 BT.2020 NCL 10-bit LIMITED range YUV 4:2:0 + Main 10 (profile_idc = 2)
    // + pure colr(nclx) = 9/16/9 (no conflicting PNG PQ ICC) + 512x512 HEIF grid!
    const YUV420Image10 yuv = rgb16_to_yuv420_bt2020_limited10(hdr);
    const heif_color_profile_nclx nclx = make_nclx(9, 16, 9, 0);

    HeifCtxGuard cg(heif_context_alloc());
    HeifEncGuard eg(create_x265_encoder(cg.ctx, quality));
    HeifHandleGuard hg(encode_yuv10_into_context(cg.ctx, eg.enc, yuv, nclx, true));
    check_heif(heif_context_set_primary_image(cg.ctx, hg.h), "set_primary_hdr_pq");
    attach_heif_exif_xmp(cg.ctx, hg.h, hdr.meta);
    write_heif_context_to_file(cg.ctx, out);
}

// Native ISO/IEC 23008-12 + ISO 21496-1 'tmap' HEIC Gain Map encoder:
//   - Strict 4:2:0 base (512x512 HEIF grid!) + hidden 8-bit 4:2:0 gain map
//   - Supports BOTH SDR-first (8-bit sRGB base -> Rec.2020 PQ derived tmap)
//     AND HDR-first (10-bit Rec.2020 PQ Main 10 base -> sRGB derived tmap)!
void encode_hdr_gm_heic_file(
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
    const bool half_gm = (std::clamp(quality, 0, 100) < 100);
    const int gm_q = compute_gain_map_quality(quality);
    const GainMapComputation gm = compute_iso21496_gain_map(hdr_lin_2020, *sdr_src, direction, half_gm);
    const std::vector<uint8_t> tmap_payload = serialize_iso21496_metadata(gm.meta, true);

    HeifCtxGuard cg(heif_context_alloc());
    HeifEncGuard eg(create_x265_encoder(cg.ctx, quality));

    // 1. Encode primary base image (512x512 grid, strict 4:2:0)
    HeifHandleGuard base_handle;
    if (hdr_first) {
        const YUV420Image10 base_yuv10 = rgb16_to_yuv420_bt2020_limited10(hdr);
        const heif_color_profile_nclx base_nclx = make_nclx(9, 16, 9, 0);
        base_handle.h = encode_yuv10_into_context(cg.ctx, eg.enc, base_yuv10, base_nclx, true);
    } else {
        const YUV420Image8 base_yuv8 = rgb8_to_yuv420_bt709_full(*sdr_src);
        const heif_color_profile_nclx base_nclx = make_nclx(1, 13, 1, 1);
        base_handle.h = encode_yuv8_into_context(cg.ctx, eg.enc, base_yuv8, base_nclx, true);
    }
    check_heif(heif_context_set_primary_image(cg.ctx, base_handle.h), "set_primary_tmap_base");
    attach_heif_exif_xmp(cg.ctx, base_handle.h, hdr_first ? hdr.meta : sdr_src->meta);

    // 2. Encode hidden 8-bit 4:2:0 gain map image at gm_q using a dedicated x265 encoder
    //    (leaves base encoder/quality untouched; 512x512 grid when > 512, single item when <= 512)
    HeifEncGuard gm_enc(create_x265_encoder(cg.ctx, gm_q));
    const YUV420Image8 gm_yuv = rgb8_to_yuv420_bt709_full(gm.gain_map);
    const heif_color_profile_nclx gm_nclx = make_nclx(2, 2, 1, 1);
    HeifHandleGuard gm_handle(encode_yuv8_into_context(cg.ctx, gm_enc.enc, gm_yuv, gm_nclx, true));

    // 3. Link ISO/IEC 23008-12 'tmap' derived item + 'altr' entity group + 'tmap' brand
    const heif_color_profile_nclx derived_nclx =
        hdr_first ? make_nclx(1, 13, 1, 1) : make_nclx(9, 16, 9, 0);
    const uint8_t derived_depth = hdr_first ? 8 : 10;
    heif_item_id tmap_id = 0;
    check_heif(
        heif_context_add_tmap_gain_map(
            cg.ctx,
            base_handle.h,
            gm_handle.h,
            hdr.width,
            hdr.height,
            derived_depth,
            &derived_nclx,
            tmap_payload.data(),
            tmap_payload.size(),
            &tmap_id),
        "add_tmap_gain_map");

    write_heif_context_to_file(cg.ctx, out);
}

}  // namespace truehdr
