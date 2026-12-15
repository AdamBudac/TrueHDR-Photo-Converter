vcpkg_from_github(
    OUT_SOURCE_PATH SOURCE_PATH
    REPO google/jpegli
    REF c7d342c25d3587ac0110c915989ad94f414b6c8d
    SHA512 0eecf49cb8ad94ae7c2d15037e882f7aeec3ef179c8d1ae6dd76e36cb2592aa2f494b5a9295c317984b5e9de41c70e456085765d512b8567cf47752f0a8c7bf0
    HEAD_REF main
)

file(COPY_FILE
    "${CMAKE_CURRENT_LIST_DIR}/CMakeLists.txt"
    "${SOURCE_PATH}/CMakeLists.txt"
)

vcpkg_cmake_configure(
    SOURCE_PATH "${SOURCE_PATH}"
)

vcpkg_cmake_install()
vcpkg_copy_pdbs()

# Rewrite installed public headers so consumers can simply `#include <jpegli/encode.h>`
# using vcpkg's libjpeg-turbo <jpeglib.h> with identical ABI.
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/include/jpegli/common.h"
    "#include \"lib/base/include_jpeglib.h\""
    "#include <stdio.h>\n#include <jpeglib.h>\n#include <setjmp.h>"
)
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/include/jpegli/encode.h"
    "#include \"lib/jpegli/common.h\""
    "#include \"jpegli/common.h\""
)
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/include/jpegli/encode.h"
    "#include \"lib/jpegli/types.h\""
    "#include \"jpegli/types.h\""
)
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/include/jpegli/decode.h"
    "#include \"lib/jpegli/common.h\""
    "#include \"jpegli/common.h\""
)
vcpkg_replace_string(
    "${CURRENT_PACKAGES_DIR}/include/jpegli/decode.h"
    "#include \"lib/jpegli/types.h\""
    "#include \"jpegli/types.h\""
)

file(REMOVE_RECURSE "${CURRENT_PACKAGES_DIR}/debug/include")

vcpkg_install_copyright(FILE_LIST "${SOURCE_PATH}/LICENSE")
