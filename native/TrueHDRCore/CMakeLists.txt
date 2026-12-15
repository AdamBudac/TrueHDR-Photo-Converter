cmake_minimum_required(VERSION 3.28)
project(TrueHDRCore LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_CXX_SCAN_FOR_MODULES OFF)

if(MSVC)
    add_compile_options(/W3 /utf-8 /EHsc /bigobj)
    add_compile_definitions(_CRT_SECURE_NO_WARNINGS NOMINMAX WIN32_LEAN_AND_MEAN)
    if(CMAKE_CXX_COMPILER_ID MATCHES "Clang")
        # Use LLVM -O3 in Release under clang-cl without static /arch:AVX512 or /arch:AVX10 flags
        # (all SIMD codecs dispatch dynamically at runtime for safe x64 portability).
        add_compile_options("$<$<CONFIG:Release>:SHELL:-Xclang -O3>")
    endif()
endif()

# ---------------------------------------------------------------------------
# Find all official C/C++ codec libraries installed via local vcpkg
# ---------------------------------------------------------------------------
find_package(PNG REQUIRED)
find_package(JPEG REQUIRED)
find_package(libjpeg-turbo CONFIG REQUIRED)
find_package(libavif CONFIG REQUIRED)
find_package(libheif CONFIG REQUIRED)
find_package(OpenEXR CONFIG REQUIRED)
find_package(Imath CONFIG REQUIRED)

# libjxl & lcms2 via pkg-config or direct find_library (vcpkg installs clean static libs)
find_path(LCMS2_INCLUDE_DIR lcms2.h REQUIRED)
find_library(LCMS2_LIBRARY NAMES lcms2 REQUIRED)

find_path(JPEGLI_INCLUDE_DIR jpegli/encode.h REQUIRED)
find_library(JPEGLI_LIBRARY NAMES jpegli REQUIRED)

find_path(JXL_INCLUDE_DIR jxl/encode.h REQUIRED)
find_library(JXL_LIBRARY NAMES jxl REQUIRED)
find_library(JXL_THREADS_LIBRARY NAMES jxl_threads REQUIRED)
find_library(JXL_CMS_LIBRARY NAMES jxl_cms REQUIRED)
find_library(HWY_LIBRARY NAMES hwy REQUIRED)
find_library(BROTLICOMMON_LIBRARY NAMES brotlicommon REQUIRED)
find_library(BROTLIENC_LIBRARY NAMES brotlienc REQUIRED)
find_library(BROTLIDEC_LIBRARY NAMES brotlidec REQUIRED)

# ---------------------------------------------------------------------------
# Official google/libultrahdr v2.0.2 via FetchContent (linked to vcpkg libjpeg-turbo)
# ---------------------------------------------------------------------------
include(FetchContent)
set(UHDR_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
set(UHDR_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(UHDR_BUILD_BENCHMARK OFF CACHE BOOL "" FORCE)
set(UHDR_BUILD_DEPS OFF CACHE BOOL "" FORCE)
set(UHDR_ENABLE_HEIF OFF CACHE BOOL "" FORCE)
set(UHDR_ENABLE_GLES OFF CACHE BOOL "" FORCE)
set(UHDR_ENABLE_INSTALL OFF CACHE BOOL "" FORCE)
set(BUILD_SHARED_LIBS OFF CACHE BOOL "" FORCE)

FetchContent_Declare(
    libultrahdr
    URL https://github.com/google/libultrahdr/archive/refs/tags/v2.0.2.tar.gz
)
FetchContent_MakeAvailable(libultrahdr)

# Force dynamic MSVC runtime (/MD) on libultrahdr targets so they match vcpkg libraries
if(MSVC)
    foreach(t uhdr-static core image_io)
        if(TARGET ${t})
            set_target_properties(${t} PROPERTIES MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>DLL")
        endif()
    endforeach()
endif()

# ---------------------------------------------------------------------------
# TrueHDRCore shared DLL (clean extern "C" ABI for C# .NET 10 [LibraryImport])
# ---------------------------------------------------------------------------
add_library(TrueHDRCore SHARED
    src/png_io.cpp
    src/jpeg_encoder.cpp
    src/avif_encoder.cpp
    src/heic_encoder.cpp
    src/jxl_encoder.cpp
    src/exr_encoder.cpp
    src/truehdr_api.cpp
)

target_compile_definitions(TrueHDRCore PRIVATE TRUEHDR_CORE_EXPORTS)
target_include_directories(TrueHDRCore
    PUBLIC
        "${CMAKE_CURRENT_SOURCE_DIR}/include"
    PRIVATE
        "${CMAKE_CURRENT_SOURCE_DIR}/src"
        "${LCMS2_INCLUDE_DIR}"
        "${JPEGLI_INCLUDE_DIR}"
        "${JXL_INCLUDE_DIR}"
        "${libultrahdr_SOURCE_DIR}"
)

# Identify the exact static target name exported by libultrahdr v2.0.2
set(UHDR_TARGET "")
foreach(cand uhdr-static uhdr ultrahdr)
    if(TARGET ${cand})
        set(UHDR_TARGET ${cand})
        break()
    endif()
endforeach()
if(NOT UHDR_TARGET)
    message(FATAL_ERROR "Could not locate libultrahdr CMake target")
endif()

target_link_libraries(TrueHDRCore PRIVATE
    PNG::PNG
    libjpeg-turbo::turbojpeg-static
    libjpeg-turbo::jpeg-static
    ${JPEGLI_LIBRARY}
    avif
    heif
    OpenEXR::OpenEXR
    Imath::Imath
    ${UHDR_TARGET}
    ${JXL_LIBRARY}
    ${JXL_THREADS_LIBRARY}
    ${JXL_CMS_LIBRARY}
    ${HWY_LIBRARY}
    ${BROTLIENC_LIBRARY}
    ${BROTLIDEC_LIBRARY}
    ${BROTLICOMMON_LIBRARY}
    ${LCMS2_LIBRARY}
)

# Static x265 on Windows uses Advapi32 (RegOpenKeyExA); libheif/libavif/etc. use standard Win32 libs
if(WIN32)
    target_link_libraries(TrueHDRCore PRIVATE advapi32)
endif()

# ---------------------------------------------------------------------------
# Native C++23 verification test binary
# ---------------------------------------------------------------------------
add_executable(truehdr_core_test tests/core_smoke_test.cpp)
target_include_directories(truehdr_core_test PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}/include"
    "${CMAKE_CURRENT_SOURCE_DIR}/src"
)
target_link_libraries(truehdr_core_test PRIVATE
    TrueHDRCore
    PNG::PNG
    libjpeg-turbo::turbojpeg-static
    avif
    heif
    OpenEXR::OpenEXR
    ${JXL_LIBRARY}
    ${JXL_THREADS_LIBRARY}
    ${JXL_CMS_LIBRARY}
    ${HWY_LIBRARY}
    ${BROTLIENC_LIBRARY}
    ${BROTLIDEC_LIBRARY}
    ${BROTLICOMMON_LIBRARY}
)
