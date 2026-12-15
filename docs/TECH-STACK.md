# 🧰 Tech Stack, Libraries & Tooling (`TECH-STACK.md`)

Pinned technical stack and developer tooling for **TrueHDR Photo Converter (`v5.1.1`)**.

---

## 1. Application, UI & Interop

| Category | Component | Pinned Version | Purpose |
|---|---|---|---|
| **Runtime / SDK** | `.NET SDK` (`C#`) | **`10.0.404`** (local `.tools/dotnet/`) | Headless core (`TrueHDR.Core`), CLI runner, out-of-process worker host, and WinUI 3 desktop app |
| **Desktop UI** | `Microsoft.WindowsAppSDK` (WinUI 3) | **`2.7.0`** | Windows 11 Fluent Design XAML UI with MicaAlt backdrop, unpackaged self-contained runtime |
| **WinUI Build Tools** | `Microsoft.Windows.SDK.BuildTools` / `.MSIX` | `10.0.28000.3231` / `1.7.261201100` | XAML compiler & PRI resource packaging (`dotnet build` / `dotnet publish` without Visual Studio) |
| **Native Interop** | Source-generated `[LibraryImport]` + C ABI | `net10.0-windows10.0.26100.0` | Zero-overhead managed-to-C++23 calls into `TrueHDRCore.dll` |
| **Testing** | `xUnit` / `xunit.runner.visualstudio` | `2.9.3` / `3.0.2` | Unit, PNG metadata, cancellation, and full end-to-end native DLL interop suite |

---

## 2. Native C++23 Codec Engine (`native/TrueHDRCore` → `TrueHDRCore.dll` `1.1.1`)

All codecs are compiled statically from official C/C++ sources using the project-local **hybrid portable toolchain** (`.tools/llvm/` `LLVM/clang-cl 23.1.7` + `lld-link` for SIMD/C++-heavy ports `highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr`, and `TrueHDRCore.dll`; `.tools/msvc/` `MSVC 14.44` for NASM/Meson ports `x265`, `dav1d`, `libjpeg-turbo`, `lcms`, `libheif`, `libavif`, `openexr`, etc.; `/MD` CRT via `native/triplets/x64-windows-portable.cmake`, pinned vcpkg baseline `794de0fc4752561d5a17c34f83195b3192e9764f`) with pure runtime dynamic SIMD dispatch (`SSE2`/`SSE4`/`AVX2`/`AVX3_DL`/`ZEN4`/`SPR`/`AVX10_2`) — **zero Python, zero FFmpeg, zero external CLI binaries**:

| Category | Library | Pinned Version | Notes / Purpose |
|---|---|---|---|
| **PNG I/O** | `libpng` | `1.6.59` | 8-bit & 16-bit PNG decoding/encoding + `cICP`, `sRGB`, `gAMA`, `cHRM`, `iCCP`, `eXIf`, `iTXt` XMP + color-space normalization |
| **JPEG SDR** | `libjpeg-turbo` (`turbojpeg`) | `3.2.1` | Default optimized `4:2:0` sRGB Baseline JPEG encoding & decoding (cleanest smooth gradients) with ICC/EXIF/XMP preservation |
| **JPEG SDR (Optional)** | `google/jpegli` (custom overlay) | `0.12` (`c7d342c25d`) | Optional psychovisual `4:2:0` sRGB `SOF0` Baseline JPEG encoder (`jpegli_*` C API, zero symbol conflict with `libjpeg-turbo`, `clang-cl` + `highway` AVX-512/AVX10.2 dynamic SIMD) |
| **Ultra HDR JPEG** | `google/libultrahdr` (CMake FetchContent) | `2.0.2` | Single-pass ISO 21496-1 Gain Map packing (`4:2:0` base + `4:2:0` adaptive gain map, `offset = 1/64`, real peak headroom, zero duplicate APP2) |
| **AVIF (SDR, PQ, GainMap)** | `libavif` + `aom` + `dav1d` | `1.4.2` / `3.15.3` / `1.5.5` | Multi-threaded 4×4 tiled 8-bit SDR (pure `colr(nclx 1/13/1)`), 10-bit PQ (`9/16/9`), and native in-memory ISO 21496-1 `tmap` Gain Map (SDR-first & HDR-first, strict `4:2:0`) |
| **HEIC (SDR, PQ, GainMap)** | `libheif` (custom overlay) + `x265` (custom 8+10-bit AVX2 overlay) + `libde265` | `1.23.7` / `4.3` / `1.1.3` | 512×512 tiled grid, explicit `colr(nclx)`, pure GPU HW-decodable HEVC `Main` (`profile_idc=1`) & `Main 10` (`profile_idc=2`, limited range `full_range_flag=0`), plus ISO/IEC 23008-12 `tmap` + `altr` Gain Map (SDR-first & HDR-first) |
| **JPEG XL (SDR, PQ, GainMap)** | `libjxl` (+ `highway`) | `0.13.0` | Multi-threaded VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`, `clang-cl` + Highway `SSE2/SSE4/AVX2/AVX3_DL/ZEN4/SPR/AVX10_2` dynamic dispatch), `RGB_D65_202_Rel_PeQ`, plus native ISO 21496-1 `jhgm` Gain Map box (SDR-first & HDR-first) |
| **OpenEXR (HDR)** | `OpenEXR` + `openjph` + `Imath` | `3.5.5` / `0.32.0` / `3.2.3` | Linear 16-bit half-float Rec.2020 (`whiteLuminance=203.0`), all 14 compressions (default `lj2k` HTJ2K via `clang-cl`-compiled `openjph` + `Imath`; `OpenEXR` core via `MSVC`) |
| **Color Management** | `lcms2` | `2.19.1` | 16-bit non-sRGB SDR PNG normalization (Display P3 / Adobe RGB / ProPhoto → sRGB) & Rec.2020 alternate ICC generation |

---

## 3. Project-Local Portable Dev Toolchain (`.tools/`, gitignored)

Bootstrapped automatically by `scripts/bootstrap-tools.ps1` without installing Visual Studio globally:

| Tool | Pinned / Installed Version | Location |
|---|---|---|
| Portable `LLVM / clang-cl` + `lld-link` | **`23.1.7`** (`x86_64-pc-windows-msvc`) | `.tools/llvm/` |
| Portable `MSVC` + `Windows 11 SDK` | `14.44.35207` (`cl.exe 19.44.35230`, C++23) + `10.0.26100.0` | `.tools/msvc/` |
| `.NET 10 SDK` | `10.0.404` | `.tools/dotnet/` |
| `CMake` / `Ninja` / `NASM` | `4.5.1` / `1.13.2` / `2.16.03` | `.tools/cmake/`, `.tools/ninja/`, `.tools/nasm/` |
| `vcpkg` | `2026-11-30` | `.tools/vcpkg/` |
| Same-drive NuGet Cache | Local `NUGET_PACKAGES` | `.tools/nuget/` (avoids WinUI `makepri.exe` cross-drive `PRI252`) |

> **Disk footprint:** `scripts/bootstrap-tools.ps1` removes installer archives after extraction and prunes unused LLVM tools/dev-libs (`~3.98 GB → ~305 MB`), while `scripts/build-all.ps1` passes `--clean-buildtrees-after-build --clean-packages-after-build` to `vcpkg install` and removes `.tools/vcpkg/downloads/` afterward — keeping the entire local `.tools/` toolchain around **`~3.94 GB`** (`-CleanCaches` reclaims caches at any time).

---

## 4. Recommended IDE Extensions (VS Code / Antigravity)

- `ms-dotnettools.csdevkit` – C# / `.NET 10` tooling
- `ms-vscode.cpptools` & `ms-vscode.cmake-tools` – `C++23` & CMake IntelliSense
- `ms-vscode.PowerShell` – PowerShell terminal integration
- `Google.google-antigravity` – Antigravity IDE
