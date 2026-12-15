cmake_minimum_required(VERSION 3.20)
project(jpegli LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

include(GNUInstallDirs)

find_package(hwy CONFIG REQUIRED)
find_package(JPEG REQUIRED)
find_package(Threads REQUIRED)

include("${CMAKE_CURRENT_SOURCE_DIR}/lib/jpegli_lists.cmake")

set(JPEGLI_SRCS "")
foreach(f IN LISTS JPEGLI_INTERNAL_JPEGLI_SOURCES)
    list(APPEND JPEGLI_SRCS "${CMAKE_CURRENT_SOURCE_DIR}/lib/${f}")
endforeach()

add_library(jpegli STATIC ${JPEGLI_SRCS})

if(MSVC)
    target_compile_definitions(jpegli PRIVATE _CRT_SECURE_NO_WARNINGS NOMINMAX)
    if(CMAKE_CXX_COMPILER_ID MATCHES "Clang")
        # Under clang-cl, keep dynamic runtime dispatch for AVX2, AVX3_DL, AVX3_ZEN4, AVX3_SPR
        # (and AVX10_2 automatically on LLVM 23+) while omitting legacy Skylake-X AVX3 and SSSE3.
        target_compile_definitions(jpegli PRIVATE
            "HWY_DISABLED_TARGETS=(HWY_AVX3|HWY_RVV|HWY_SSSE3|HWY_SVE|HWY_SVE2|HWY_SVE_256|HWY_SVE2_128)"
        )
    else()
        # Match upstream Highway target defaults for pure MSVC
        target_compile_definitions(jpegli PRIVATE
            "HWY_DISABLED_TARGETS=(HWY_AVX3|HWY_AVX3_SPR|HWY_AVX3_ZEN4|HWY_RVV|HWY_SSSE3|HWY_SVE|HWY_SVE2|HWY_SVE_256|HWY_SVE2_128)"
        )
    endif()
endif()

target_include_directories(jpegli PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}"
    ${JPEG_INCLUDE_DIRS}
)

target_link_libraries(jpegli PUBLIC
    hwy::hwy
    Threads::Threads
)

install(TARGETS jpegli
    ARCHIVE DESTINATION "${CMAKE_INSTALL_LIBDIR}"
    LIBRARY DESTINATION "${CMAKE_INSTALL_LIBDIR}"
    RUNTIME DESTINATION "${CMAKE_INSTALL_BINDIR}"
)

install(FILES
    "${CMAKE_CURRENT_SOURCE_DIR}/lib/jpegli/common.h"
    "${CMAKE_CURRENT_SOURCE_DIR}/lib/jpegli/decode.h"
    "${CMAKE_CURRENT_SOURCE_DIR}/lib/jpegli/encode.h"
    "${CMAKE_CURRENT_SOURCE_DIR}/lib/jpegli/types.h"
    DESTINATION "${CMAKE_INSTALL_INCLUDEDIR}/jpegli"
)
