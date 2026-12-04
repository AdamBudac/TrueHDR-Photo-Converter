// TrueHDR extension: ISO/IEC 23008-12 + ISO 21496-1 'tmap' derived item writer
#include "file.h"
#include "box.h"
#include "nclx.h"

heif_error heif_context_add_tmap_gain_map(heif_context* ctx,
                                          const heif_image_handle* base_handle,
                                          const heif_image_handle* gain_map_handle,
                                          uint32_t width,
                                          uint32_t height,
                                          uint8_t derived_bit_depth,
                                          const heif_color_profile_nclx* derived_nclx,
                                          const uint8_t* iso21496_data,
                                          size_t iso21496_size,
                                          heif_item_id* out_tmap_id)
{
  return exception_guard([&]() -> heif_error {
    if (!ctx || !base_handle || !gain_map_handle || !iso21496_data || iso21496_size == 0) {
      return {heif_error_Usage_error, heif_suberror_Null_pointer_argument,
              "Invalid arguments to heif_context_add_tmap_gain_map"};
    }

    auto file = ctx->context->get_heif_file();
    if (!file) {
      return {heif_error_Usage_error, heif_suberror_Unspecified, "Missing HeifFile"};
    }

    const heif_item_id base_id = base_handle->image->get_id();
    const heif_item_id gm_id = gain_map_handle->image->get_id();

    if (auto gm_infe = file->get_infe_box(gm_id)) {
      gm_infe->set_hidden_item(true);
    }

    auto tmap_res = file->add_new_image(fourcc("tmap"));
    if (!tmap_res) {
      return tmap_res.error().error_struct(ctx->context.get());
    }
    const heif_item_id tmap_id = *tmap_res;

    std::vector<uint8_t> payload(iso21496_data, iso21496_data + iso21496_size);
    file->append_iloc_data(tmap_id, payload, 0);
    file->add_iref_reference(tmap_id, fourcc("dimg"), {base_id, gm_id});
    file->add_ispe_property(tmap_id, width, height, false);

    auto pixi = std::make_shared<Box_pixi>();
    pixi->add_channel_bits(derived_bit_depth);
    pixi->add_channel_bits(derived_bit_depth);
    pixi->add_channel_bits(derived_bit_depth);
    file->add_property(tmap_id, pixi, false);

    if (derived_nclx) {
      auto nclx = std::make_shared<color_profile_nclx>();
      nclx->set_from_heif_color_profile_nclx(derived_nclx);
      auto colr = std::make_shared<Box_colr>();
      colr->set_color_profile(nclx);
      file->add_property(tmap_id, colr, false);
    }

    auto altr = std::make_shared<Box_EntityToGroup>();
    altr->set_short_type(fourcc("altr"));
    altr->set_group_id(tmap_id + 10000);
    altr->set_item_ids({tmap_id, base_id});
    file->add_entity_group_box(altr);

    if (auto ftyp = file->get_ftyp_box()) {
      ftyp->add_compatible_brand(fourcc("tmap"));
    }

    if (out_tmap_id) {
      *out_tmap_id = tmap_id;
    }
    return heif_error_ok;
  });
}
