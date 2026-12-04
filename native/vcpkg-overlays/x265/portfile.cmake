vcpkg_from_github(
    OUT_SOURCE_PATH SOURCE_PATH
    REPO Multicorewareinc/x265
    REF "${VERSION}"
    SHA512 270d0db180ecebfc5c2f1fe6451be66042fab69273d073428f4af00420fa0f8b792ecdc71ec1a15ee2860e3b6a325c56295143f117e94fa3616f0ccecb2ded75
    HEAD_REF master
    PATCHES
        disable-install-pdb.patch
        version.patch
        linkage.diff
        pkgconfig.diff
        pthread.diff
        compiler-target.diff
        neon.diff
        advapi32.patch # Required since v4.2 as it is now using RegOpenKeyExA, RegQueryValueExA & RegCloseKey
)

vcpkg_check_features(OUT_FEATURE_OPTIONS OPTIONS
    FEATURES
        tool   ENABLE_CLI
)

if(VCPKG_TARGET_ARCHITECTURE STREQUAL "x86" OR VCPKG_TARGET_ARCHITECTURE STREQUAL "x64")
    vcpkg_find_acquire_program(NASM)
    list(APPEND OPTIONS "-DNASM_EXECUTABLE=${NASM}")
    if(VCPKG_LIBRARY_LINKAGE STREQUAL "static" AND NOT VCPKG_TARGET_IS_WINDOWS AND NOT VCPKG_TARGET_IS_OSX)
        list(APPEND OPTIONS "-DENABLE_ASSEMBLY=OFF")
    endif()
elseif(VCPKG_TARGET_IS_WINDOWS)
    list(APPEND OPTIONS "-DENABLE_ASSEMBLY=OFF")
endif()

string(COMPARE EQUAL "${VCPKG_LIBRARY_LINKAGE}" "dynamic" ENABLE_SHARED)

# Quote NASM -I include path so spaces in repository paths (e.g. "GitHub repositories") work cleanly.
vcpkg_replace_string(
    "${SOURCE_PATH}/source/cmake/CMakeASM_NASMInformation.cmake"
    "-I \${CMAKE_CURRENT_SOURCE_DIR}/../common/x86/"
    "-I\"\${CMAKE_CURRENT_SOURCE_DIR}/../common/x86/\""
)

# Build multi-bit-depth (8-bit + 10-bit) static library on Windows x64 so libheif
# can encode both 8-bit SDR HEIC and 10-bit Rec.2020 PQ HDR HEIC cleanly.
set(MULTILIB_OPTIONS "")
set(X265_10BIT_LIB "")
if(VCPKG_TARGET_IS_WINDOWS AND VCPKG_TARGET_ARCHITECTURE STREQUAL "x64" AND VCPKG_LIBRARY_LINKAGE STREQUAL "static")
    vcpkg_cmake_configure(
        SOURCE_PATH "${SOURCE_PATH}/source"
        OPTIONS
            ${OPTIONS}
            -DHIGH_BIT_DEPTH=ON
            -DEXPORT_C_API=OFF
            -DENABLE_SHARED=OFF
            -DENABLE_CLI=OFF
            -DMAIN12=OFF
            -DENABLE_PIC=ON
            -DENABLE_LIBNUMA=OFF
            -DCMAKE_DISABLE_FIND_PACKAGE_VLD=ON
            "-DVERSION=${VERSION}"
        MAYBE_UNUSED_VARIABLES
            ENABLE_LIBNUMA
    )
    vcpkg_cmake_build(TARGET x265-static)

    set(X265_10BIT_SRC "${CURRENT_BUILDTREES_DIR}/${TARGET_TRIPLET}-rel/x265-static.lib")
    set(X265_10BIT_LIB "${CURRENT_BUILDTREES_DIR}/x265-static10.lib")
    file(COPY_FILE "${X265_10BIT_SRC}" "${X265_10BIT_LIB}")
    file(REMOVE_RECURSE "${CURRENT_BUILDTREES_DIR}/${TARGET_TRIPLET}-rel")

    list(APPEND MULTILIB_OPTIONS
        -DLINKED_10BIT=ON
        "-DEXTRA_LIB=${X265_10BIT_LIB}"
    )
endif()

vcpkg_cmake_configure(
    SOURCE_PATH "${SOURCE_PATH}/source"
    OPTIONS
        ${OPTIONS}
        ${MULTILIB_OPTIONS}
        -DENABLE_SHARED=${ENABLE_SHARED}
        -DENABLE_PIC=ON
        -DENABLE_LIBNUMA=OFF
        -DCMAKE_DISABLE_FIND_PACKAGE_VLD=ON
        "-DVERSION=${VERSION}"
    OPTIONS_DEBUG
        -DENABLE_CLI=OFF
    MAYBE_UNUSED_VARIABLES
        ENABLE_LIBNUMA
)

vcpkg_cmake_install()

# Merge 10-bit static archive into the installed 8-bit x265-static.lib so downstream
# consumers (libheif) link both 8-bit and 10-bit x265_api_get() entry points seamlessly.
if(X265_10BIT_LIB AND EXISTS "${CURRENT_PACKAGES_DIR}/lib/x265-static.lib")
    set(X265_8BIT_TMP "${CURRENT_BUILDTREES_DIR}/x265-static8-copy.lib")
    file(COPY_FILE "${CURRENT_PACKAGES_DIR}/lib/x265-static.lib" "${X265_8BIT_TMP}")
    vcpkg_execute_required_process(
        COMMAND lib.exe /NOLOGO "/OUT:${CURRENT_PACKAGES_DIR}/lib/x265-static.lib" "${X265_8BIT_TMP}" "${X265_10BIT_LIB}"
        WORKING_DIRECTORY "${CURRENT_PACKAGES_DIR}/lib"
        LOGNAME "x265-merge-multilib-${TARGET_TRIPLET}"
    )
endif()

vcpkg_copy_pdbs()
vcpkg_fixup_pkgconfig()

if("tool" IN_LIST FEATURES)
    vcpkg_copy_tools(TOOL_NAMES x265 AUTO_CLEAN)
endif()

if(VCPKG_TARGET_IS_WINDOWS AND VCPKG_LIBRARY_LINKAGE STREQUAL "dynamic")
    vcpkg_replace_string("${CURRENT_PACKAGES_DIR}/include/x265.h" "#ifdef X265_API_IMPORTS" "#if 1")
endif()

file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/debug/include")

vcpkg_install_copyright(FILE_LIST "${SOURCE_PATH}/COPYING")
