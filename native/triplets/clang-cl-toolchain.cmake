# Portable LLVM/Clang (clang-cl + lld-link + llvm-lib) chainload toolchain for TrueHDR.
# Uses the project-local MSVC 14.44 CRT/STL and Windows 11 SDK 26100 (100% MSVC /MD ABI compatible).
# Never enables static /arch:AVX512 or /arch:AVX10 — SIMD libraries use dynamic runtime CPUID dispatch.

if(NOT _TRUEHDR_CLANG_CL_TOOLCHAIN)
    set(_TRUEHDR_CLANG_CL_TOOLCHAIN 1)

    set(_TRUEHDR_LLVM_HINTS "")
    if(DEFINED ENV{LLVM_ROOT} AND EXISTS "$ENV{LLVM_ROOT}/bin")
        list(APPEND _TRUEHDR_LLVM_HINTS "$ENV{LLVM_ROOT}/bin")
    endif()
    get_filename_component(_TRUEHDR_LOCAL_LLVM_BIN "${CMAKE_CURRENT_LIST_DIR}/../../.tools/llvm/bin" ABSOLUTE)
    if(EXISTS "${_TRUEHDR_LOCAL_LLVM_BIN}")
        list(APPEND _TRUEHDR_LLVM_HINTS "${_TRUEHDR_LOCAL_LLVM_BIN}")
    endif()

    find_program(_TRUEHDR_CLANG_CL NAMES clang-cl clang-cl.exe HINTS ${_TRUEHDR_LLVM_HINTS} REQUIRED)
    find_program(_TRUEHDR_LLD_LINK NAMES lld-link lld-link.exe HINTS ${_TRUEHDR_LLVM_HINTS} REQUIRED)
    find_program(_TRUEHDR_LLVM_LIB NAMES llvm-lib llvm-lib.exe HINTS ${_TRUEHDR_LLVM_HINTS} REQUIRED)

    # Locate Windows SDK rc.exe and mt.exe explicitly so CMake/Ninja never falls back to bare 'rc' or llvm-mt.
    set(_TRUEHDR_WINSDK_HINTS "")
    file(GLOB _TRUEHDR_WINSDK_BINS LIST_DIRECTORIES true
        "${CMAKE_CURRENT_LIST_DIR}/../../.tools/msvc/Windows Kits/10/bin/*/x64")
    if(_TRUEHDR_WINSDK_BINS)
        list(APPEND _TRUEHDR_WINSDK_HINTS ${_TRUEHDR_WINSDK_BINS})
    endif()
    if(DEFINED ENV{WindowsSdkBinPath} AND EXISTS "$ENV{WindowsSdkBinPath}")
        list(APPEND _TRUEHDR_WINSDK_HINTS "$ENV{WindowsSdkBinPath}/x64")
    endif()
    find_program(_TRUEHDR_RC NAMES rc rc.exe HINTS ${_TRUEHDR_WINSDK_HINTS})
    find_program(_TRUEHDR_MT NAMES mt mt.exe HINTS ${_TRUEHDR_WINSDK_HINTS})

    set(CMAKE_C_COMPILER "${_TRUEHDR_CLANG_CL}" CACHE FILEPATH "" FORCE)
    set(CMAKE_CXX_COMPILER "${_TRUEHDR_CLANG_CL}" CACHE FILEPATH "" FORCE)
    set(CMAKE_LINKER "${_TRUEHDR_LLD_LINK}" CACHE FILEPATH "" FORCE)
    set(CMAKE_AR "${_TRUEHDR_LLVM_LIB}" CACHE FILEPATH "" FORCE)
    set(CMAKE_CXX_SCAN_FOR_MODULES OFF CACHE BOOL "" FORCE)
    if(_TRUEHDR_RC)
        set(CMAKE_RC_COMPILER "${_TRUEHDR_RC}" CACHE FILEPATH "" FORCE)
    endif()
    if(_TRUEHDR_MT)
        set(CMAKE_MT "${_TRUEHDR_MT}" CACHE FILEPATH "" FORCE)
    endif()

    # Delegate standard Windows /MD, /utf-8, and linker flags to vcpkg's windows.cmake
    # (which automatically suppresses /MP when CMAKE_CXX_COMPILER matches clang-cl.exe).
    if(DEFINED _VCPKG_ROOT_DIR AND EXISTS "${_VCPKG_ROOT_DIR}/scripts/toolchains/windows.cmake")
        include("${_VCPKG_ROOT_DIR}/scripts/toolchains/windows.cmake")
    else()
        get_filename_component(_TRUEHDR_VCPKG_WIN_TC "${CMAKE_CURRENT_LIST_DIR}/../../.tools/vcpkg/scripts/toolchains/windows.cmake" ABSOLUTE)
        if(EXISTS "${_TRUEHDR_VCPKG_WIN_TC}")
            include("${_TRUEHDR_VCPKG_WIN_TC}")
        endif()
    endif()
endif()
