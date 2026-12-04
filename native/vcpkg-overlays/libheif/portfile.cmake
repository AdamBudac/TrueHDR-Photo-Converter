vcpkg_from_github(
    OUT_SOURCE_PATH SOURCE_PATH
    REPO  strukturag/libheif
    REF "v${VERSION}"
    SHA512 e3b59c0ab6da9a86273d3f6de693d5d1fc955c84d97ca5514c58c62b6ff8ece44e81e215a126d6dbb4248b1e344f60251443c520058033fd71a7282263492180
    HEAD_REF master
    PATCHES
        cxx-linkage-pkgconfig.diff
        find-modules.diff
        gdk-pixbuf.patch
        symbol-exports.diff
        vvc-pkgconfig.patch
)

# TrueHDR patch 1: Emit standard HW-decodable HEVC Main (idc=1) and Main 10 (idc=2)
# instead of Main Still Picture (idc=3) / Main 10 Intra RExt (idc=4). In x265 level.cpp,
# totalFrames==1 or keyframeMax<=1 forces intraConstraintFlag -> MAINREXT (idc=4) on 10-bit!
# Setting totalFrames=0 + keyframeMax=250 + bframes=0 + lookaheadDepth=0 emits pure Main / Main 10
# while still flushing a single IDR frame immediately on frame 0.
vcpkg_replace_string(
    "${SOURCE_PATH}/libheif/plugins/encoder_x265.cc"
    "api->param_apply_profile(param, \"mainstillpicture\");"
    "api->param_apply_profile(param, \"main\"); param->keyframeMax = 250; param->bframes = 0; param->lookaheadDepth = 0; param->bRepeatHeaders = 1;"
)
vcpkg_replace_string(
    "${SOURCE_PATH}/libheif/plugins/encoder_x265.cc"
    "api->param_apply_profile(param, \"main10-intra\");"
    "api->param_apply_profile(param, \"main10\"); if (!image_sequence) { param->keyframeMax = 250; param->bframes = 0; param->lookaheadDepth = 0; param->bRepeatHeaders = 1; }"
)
vcpkg_replace_string(
    "${SOURCE_PATH}/libheif/plugins/encoder_x265.cc"
    "param->totalFrames = image_sequence ? 0 : 1;"
    "param->totalFrames = 0;"
)

# TrueHDR patch 2: Add ISO/IEC 23008-12 + ISO 21496-1 'tmap' Gain Map C API.
vcpkg_replace_string(
    "${SOURCE_PATH}/libheif/api/libheif/heif_encoding.h"
    "#ifdef __cplusplus\n}"
    "LIBHEIF_API\nheif_error heif_context_add_tmap_gain_map(heif_context* ctx,\n                                          const heif_image_handle* base_handle,\n                                          const heif_image_handle* gain_map_handle,\n                                          uint32_t width,\n                                          uint32_t height,\n                                          uint8_t derived_bit_depth,\n                                          const heif_color_profile_nclx* derived_nclx,\n                                          const uint8_t* iso21496_data,\n                                          size_t iso21496_size,\n                                          heif_item_id* out_tmap_id);\n\n#ifdef __cplusplus\n}"
)
file(READ "${CMAKE_CURRENT_LIST_DIR}/tmap_extension.inc" TMAP_IMPL)
file(APPEND "${SOURCE_PATH}/libheif/api/libheif/heif_encoding.cc" "\n${TMAP_IMPL}\n")

vcpkg_check_features(OUT_FEATURE_OPTIONS FEATURE_OPTIONS
    FEATURES
        aom         WITH_AOM_DECODER
        aom         WITH_AOM_ENCODER
        aom         VCPKG_LOCK_FIND_PACKAGE_AOM
        dav1d       WITH_DAV1D
        dav1d       VCPKG_LOCK_FIND_PACKAGE_DAV1D
        gdk-pixbuf  WITH_GDK_PIXBUF
        hevc        WITH_X265
        hevc        VCPKG_LOCK_FIND_PACKAGE_X265
        iso23001-17 WITH_UNCOMPRESSED_CODEC
        kvazaar     WITH_KVAZAAR
        kvazaar     VCPKG_LOCK_FIND_PACKAGE_kvazaar
        header-compression WITH_HEADER_COMPRESSION
        jpeg        WITH_JPEG_DECODER
        jpeg        WITH_JPEG_ENCODER
        jpeg        VCPKG_LOCK_FIND_PACKAGE_JPEG
        libde265    WITH_LIBDE265
        libde265    VCPKG_LOCK_FIND_PACKAGE_LIBDE265
        openjpeg    WITH_OpenJPEG_DECODER
        openjpeg    WITH_OpenJPEG_ENCODER
        openjpeg    VCPKG_LOCK_FIND_PACKAGE_OpenJPEG
        uvg266      WITH_UVG266
        uvg266      VCPKG_LOCK_FIND_PACKAGE_UVG266
        vvdec       WITH_VVDEC
        vvdec       VCPKG_LOCK_FIND_PACKAGE_vvdec
        vvenc       WITH_VVENC
        vvenc       VCPKG_LOCK_FIND_PACKAGE_vvenc
        x264        WITH_X264
        h264-decoder WITH_OpenH264_DECODER
        h264-decoder VCPKG_LOCK_FIND_PACKAGE_OpenH264
)

if(WITH_UNCOMPRESSED_CODEC OR WITH_HEADER_COMPRESSION)
    set(VCPKG_LOCK_FIND_PACKAGE_ZLIB ON)
    set(VCPKG_LOCK_FIND_PACKAGE_Brotli ON)
else()
    set(VCPKG_LOCK_FIND_PACKAGE_ZLIB OFF)
    set(VCPKG_LOCK_FIND_PACKAGE_Brotli OFF)
endif()

vcpkg_find_acquire_program(PKGCONFIG)
set(ENV{PKG_CONFIG} "${PKGCONFIG}")

string(COMPARE EQUAL "${VCPKG_LIBRARY_LINKAGE}" "dynamic" DAV1D_PLUGIN)

vcpkg_cmake_configure(
    SOURCE_PATH "${SOURCE_PATH}"
    OPTIONS
        -DBUILD_TESTING=OFF
        -DBUILD_DOCUMENTATION=OFF
        -DCMAKE_COMPILE_WARNING_AS_ERROR=OFF
        "-DCMAKE_PROJECT_INCLUDE=${CURRENT_PORT_DIR}/cmake-project-include.cmake"
        -DPLUGIN_DIRECTORY=  # empty
        -DWITH_EXAMPLES=OFF
        -DWITH_EXAMPLE_HEIF_THUMB=OFF
        -DWITH_EXAMPLE_HEIF_VIEW=OFF
        -DWITH_LIBSHARPYUV=OFF
        -DWITH_DAV1D_PLUGIN=${DAV1D_PLUGIN}
        -DVCPKG_LOCK_FIND_PACKAGE_ZLIB=${VCPKG_LOCK_FIND_PACKAGE_ZLIB}
        -DVCPKG_LOCK_FIND_PACKAGE_Brotli=${VCPKG_LOCK_FIND_PACKAGE_Brotli}
        ${FEATURE_OPTIONS}
    OPTIONS_RELEASE
        "-DPLUGIN_INSTALL_DIRECTORY=${CURRENT_PACKAGES_DIR}/plugins/libheif"
    OPTIONS_DEBUG
        "-DPLUGIN_INSTALL_DIRECTORY=${CURRENT_PACKAGES_DIR}/debug/plugins/libheif"
    MAYBE_UNUSED_VARIABLES
        # Discovery locks are consumed only when the corresponding codec or compression feature is enabled.
        VCPKG_LOCK_FIND_PACKAGE_AOM
        VCPKG_LOCK_FIND_PACKAGE_Brotli
        VCPKG_LOCK_FIND_PACKAGE_DAV1D
        VCPKG_LOCK_FIND_PACKAGE_JPEG
        VCPKG_LOCK_FIND_PACKAGE_kvazaar
        VCPKG_LOCK_FIND_PACKAGE_LIBDE265
        VCPKG_LOCK_FIND_PACKAGE_OpenH264
        VCPKG_LOCK_FIND_PACKAGE_OpenJPEG
        VCPKG_LOCK_FIND_PACKAGE_UVG266
        VCPKG_LOCK_FIND_PACKAGE_vvdec
        VCPKG_LOCK_FIND_PACKAGE_vvenc
        VCPKG_LOCK_FIND_PACKAGE_X265
        VCPKG_LOCK_FIND_PACKAGE_ZLIB
)
vcpkg_cmake_install()
vcpkg_copy_pdbs()
vcpkg_cmake_config_fixup(CONFIG_PATH "lib/cmake/libheif")
vcpkg_fixup_pkgconfig()

set(config_dependencies "include(CMakeFindDependencyMacro)\n")
if ("aom" IN_LIST FEATURES)
    string(APPEND config_dependencies "find_dependency(AOM CONFIG)\n")
endif()
if (WITH_VVDEC)
    string(APPEND config_dependencies "find_dependency(vvdec CONFIG)\n")
endif()
if (WITH_VVENC)
    string(APPEND config_dependencies "find_dependency(vvenc CONFIG)\n")
endif()
if (WITH_UNCOMPRESSED_CODEC OR WITH_HEADER_COMPRESSION)
    string(APPEND config_dependencies "find_dependency(ZLIB)\n")
endif()
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/share/libheif/libheif-config.cmake"
    "# Generated by CMake"
    "# Generated by CMake\n${config_dependencies}"
)

if (VCPKG_LIBRARY_LINKAGE STREQUAL "dynamic")
    vcpkg_replace_string("${CURRENT_PACKAGES_DIR}/include/libheif/heif_export.h" "!defined(LIBHEIF_STATIC_BUILD)" "1")
else()
    vcpkg_replace_string("${CURRENT_PACKAGES_DIR}/include/libheif/heif_export.h" "!defined(LIBHEIF_STATIC_BUILD)" "0")
endif()

file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/debug/include")
file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/debug/share")
file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/lib/libheif" "${CURRENT_PACKAGES_DIR}/debug/lib/libheif")

file(GLOB maybe_plugins "${CURRENT_PACKAGES_DIR}/plugins/libheif/*")
if(maybe_plugins STREQUAL "")
    file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/plugins" "${CURRENT_PACKAGES_DIR}/debug/plugins")
endif()

vcpkg_install_copyright(FILE_LIST "${SOURCE_PATH}/COPYING")
