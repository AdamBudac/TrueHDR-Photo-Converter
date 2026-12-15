set(VCPKG_TARGET_ARCHITECTURE x64)
set(VCPKG_CRT_LINKAGE dynamic)
set(VCPKG_LIBRARY_LINKAGE static)
set(VCPKG_BUILD_TYPE release)
set(VCPKG_PLATFORM_TOOLSET v143)

# Hybrid LLVM/clang-cl + MSVC build strategy (100% MSVC /MD ABI compatible):
# - C++/SIMD-heavy ports compile with clang-cl (-Xclang -O3) + lld-link + llvm-lib so Google Highway
#   and C++ intrinsics get LLVM's optimizer AND unlock dynamic runtime AVX-512 / AVX10.2 dispatch.
# - NASM/Meson-dominated ports (x265, dav1d, libjpeg-turbo, lcms, libheif, libavif, etc.) and openexr
#   (whose OpenEXRCore uses unattributed MSVC-style SSE4.1/AVX2 intrinsics, while its heavy HTJ2K codec
#   openjph + imath are compiled with clang-cl) stay on MSVC cl.exe for zero-risk build compatibility.
# - Dynamic runtime dispatch ONLY: never pass static /arch:AVX512, /arch:AVX10, -march=native, or APX.
get_filename_component(_TRUEHDR_CLANG_CL_EXE "${CMAKE_CURRENT_LIST_DIR}/../../.tools/llvm/bin/clang-cl.exe" ABSOLUTE)
if(EXISTS "${_TRUEHDR_CLANG_CL_EXE}" AND PORT MATCHES "^(highway|libjxl|jpegli|aom|openjph|imath|libpng|libultrahdr)$")
    set(VCPKG_LOAD_VCVARS_ENV ON)
    set(VCPKG_CHAINLOAD_TOOLCHAIN_FILE "${CMAKE_CURRENT_LIST_DIR}/clang-cl-toolchain.cmake")
    set(VCPKG_C_FLAGS_RELEASE "-Xclang -O3")
    set(VCPKG_CXX_FLAGS_RELEASE "-Xclang -O3")

    if(PORT STREQUAL "libjxl")
        # Keep AVX3_DL (default ON) + AVX10_2 (automatic on LLVM 23+) and opt in to Zen 4/5 & SPR
        # dynamic runtime dispatch targets (safe on AVX2-only CPUs via Highway CPUID + XCR0 checks).
        list(APPEND VCPKG_CMAKE_CONFIGURE_OPTIONS
            -DJPEGXL_ENABLE_HWY_AVX3_ZEN4=ON
            -DJPEGXL_ENABLE_HWY_AVX3_SPR=ON
        )
    endif()
endif()
