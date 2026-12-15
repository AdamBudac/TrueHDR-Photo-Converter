# 🛠️ Developer Guide (`README-DEVELOPER.md`)

Technical guide for setting up, developing, testing, and building **TrueHDR Photo Converter (`v5.1.1`)** (`.NET 10` `C#` + **WinUI 3** + **`C++23` `TrueHDRCore.dll` `1.1.1`**).

---

## 1. Architecture Overview

- `native/TrueHDRCore/` – C++23 native codec DLL (`1.1.1`: `include/truehdr_core.h`, `src/{common,color_math,iso21496}.hpp`, `src/{png_io,jpeg_encoder,avif_encoder,heic_encoder,jxl_encoder,exr_encoder,truehdr_api}.cpp`, `tests/core_smoke_test.cpp`). Built with `clang-cl 23.1.7` + `lld-link` against MSVC `/MD` CRT; zero Python, zero FFmpeg, and zero external CLI dependencies.
- `native/vcpkg.json` & `native/triplets/{x64-windows-portable,clang-cl-toolchain}.cmake` – Hybrid portable static release builds (`/MD` CRT): `LLVM/clang-cl 23.1.7` for SIMD/C++-heavy ports (`highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr`) enabling full runtime dynamic SIMD dispatch (`SSE2/SSE4/AVX2/AVX3_DL/ZEN4/SPR/AVX10_2`), and `MSVC 14.44` for NASM/Meson ports and `openexr` (`x265`, `dav1d`, `libjpeg-turbo`, `lcms`, `libheif`, `libavif`, `openexr`, `libde265`, etc.), plus CMake FetchContent `google/libultrahdr v2.0.2`.
- `native/vcpkg-overlays/` – Three custom port overlays:
  - `jpegli/` – Builds standalone `google/jpegli` (`jpegli.lib` with `jpegli_*` C API and identical `<jpeglib.h>` ABI as `libjpeg-turbo`, zero symbol collisions, `clang-cl` + Highway AVX-512/AVX10.2 dynamic SIMD).
  - `x265/` – Builds multi-bit-depth **8-bit + 10-bit AVX2 SIMD `x265 4.3`** merged into a unified `x265-static.lib` (with quoted NASM include paths for spaces in directories).
  - `libheif/` – Patches `libheif 1.23.7` (`encoder_x265.cc` for pure HW-decodable HEVC `Main`/`Main 10` profiles + `tmap_extension.inc` adding ISO/IEC 23008-12 `heif_context_add_tmap_gain_map`).
- `src/TrueHDR.Core/` – Headless `.NET 10` class library (`Models/`, `Services/`, `Cli/`):
  - `PngMetadataInspector.cs` – Header-only PNG chunk scanner (`cICP`, ICC `cicp`, `cLLI`/`mDCV`, `iCCP`, `sRGB`) providing `TryDetectHdr` and structured `InspectColorInfo` for real HDR detection and non-canonical color-space logging without decoding pixels.
  - `FileClassifier.cs` & `FileRenamer.cs` – Metadata-first classification with filename fallback, Color/B&W (`_BW`) grouping, collision-safe `_SDR`/`_BW_SDR`/`_HDR`/`_BW_HDR` normalization, optional `_SDR` target suffix (`SdrSuffixEnabled`), and 64-bit counter (`0`–`999,999,999,999`) + Auto/Manual zerofill planning.
  - `NativeCodecBridge.cs` & `OutOfProcessCodecEngine.cs` – Source-generated `[LibraryImport]` bridge plus hidden child worker process (`--worker-loop --parent-pid <pid>`, UTF-8 without BOM JSON IPC) enabling `< 50 ms` instant cancellation.
  - `ConversionPipeline.cs` & `BatchProcessor.cs` – Atomic `Tempfile_*` writes, 2-attempt retry, per-output live progress (`ProgressStage`, `CurrentOutput`, `CurrentOutputFile`), PNG color-space normalization notices, and structured logs.
  - `Cli/CliRunner.cs` – Headless CLI runner (`--cli`, `--input`, `--overwrite`, `--settings`, `--gm-direction`, `--jpeg-encoder`, `--sdr-suffix`, `--no-sdr-suffix`, `--version`).
  - `SettingsStore.cs` & `UpdateChecker.cs` – Split `settings_app.ini` / `settings_data.cfg` persistence and GitHub Pages / Releases version checker (`v5.1.1`).
- `src/TrueHDRPhotoConverter/` – WinUI 3 Fluent Design Windows 11 desktop host (`Program.cs`, `App.xaml`, `MainWindow.xaml/.cs`, `Services/{LocalizationService,NativeFolderPicker}.cs`, `Views/SummaryDialog.cs`).
- `tests/TrueHDR.Core.Tests/` – xUnit unit, PNG metadata, cancellation, and full 15-output native DLL interop pipeline tests.
- `web/` & `.github/workflows/pages.yml` – Zero-build static GitHub Pages website (`index.html`, `styles.css`, `app.js`, `assets/`, `.nojekyll`, refreshed via `scripts/capture-web-screenshots.ps1`) plus `web/version.json` consumed by `UpdateChecker.cs` and deployed automatically via GitHub Actions (`Settings → Pages → Source: GitHub Actions`).

---

## 2. Local Setup & Build — Zero Global Visual Studio Needed

All developer tools live locally inside gitignored `.tools/`:

1. **Bootstrap local toolchain (first time only):**
   ```powershell
   pwsh -File .\scripts\bootstrap-tools.ps1
   ```
   Installs `.tools/dotnet/` (`.NET 10 SDK`), `.tools/msvc/` (portable `MSVC 14.44` + `Windows 11 SDK 26100` + `vcvars` shims), `.tools/llvm/` (portable `LLVM/clang-cl 23.1.7` + `lld-link`), `.tools/cmake/`, `.tools/ninja/`, `.tools/nasm/`, `.tools/vcpkg/`, and configures same-drive `.tools/nuget/` cache (required so WinUI `makepri.exe` avoids cross-drive `PRI252` errors).
   After extraction, the script automatically deletes temporary installer archives (`.tools/_downloads/`, `.tools/downloads/`, `dotnet-install.ps1`) and prunes `.tools/llvm/` from `~3.98 GB` down to `~305 MB` by keeping only the 8 build tools (`clang-cl`, `lld-link`, `llvm-lib`, `llvm-ar`, `llvm-rc`, `llvm-mt`, `llvm-ranlib`, `llvm-nm`) plus `lib/clang/` (compiler intrinsics & runtime builtins).
2. **Build everything + run C++23 & xUnit tests:**
   ```powershell
   pwsh -File .\scripts\build-all.ps1
   ```
   When building native `vcpkg` ports for the first time, `build-all.ps1` passes `--clean-buildtrees-after-build --clean-packages-after-build` and removes `.tools/vcpkg/downloads/` once all static codec libraries are installed into `native/vcpkg_installed/`. Both `CMakeLists.txt` and `clang-cl-toolchain.cmake` set `CMAKE_CXX_SCAN_FOR_MODULES=OFF` so CMake 4.5+ never invokes pruned `clang-scan-deps.exe` on header-only C++23 code.
3. **Build + publish portable self-contained WinUI 3 release (`dist/TrueHDRPhotoConverter/`):**
   ```powershell
   pwsh -File .\scripts\build-all.ps1 -Publish
   ```
4. **Interactive shell development (optional):**
   ```powershell
   . .\scripts\use-tools-env.ps1
   dotnet test .\tests\TrueHDR.Core.Tests\TrueHDR.Core.Tests.csproj -c Release -p:Platform=x64
   ```

---

## 3. Workspace Disk Footprint & Cache Cleanup

Because all C++23, Windows 11 SDK, `.NET 10`, and WinUI 3 dependencies are stored locally inside `.tools/` instead of globally under `C:\Program Files\Microsoft Visual Studio` and `%USERPROFILE%\.nuget`, a freshly cleaned development workspace uses **`~5.0–5.2 GB`** total (`~2.3 MB` of repository source + Git history):

- `.tools/` (`~3.94 GB`): `nuget/` (`~1.52 GB`), `msvc/` (`~1.19 GB`), `dotnet/` (`~775 MB`), pruned `llvm/` (`~305 MB`), `cmake/` (`~143 MB`), `vcpkg/` metadata (`~36 MB`), `nasm/` + `ninja/` (`~3 MB`).
- `native/vcpkg_installed/` (`~533 MB`): prebuilt static release codec libraries (keeps incremental C++ rebuilds down to seconds).
- `src/` + `tests/` + `native/build/` + `dist/` (`~500 MB`): compiled build outputs and published release package.

To reclaim temporary archives, unused LLVM files, and `vcpkg` `buildtrees`/`packages`/`downloads` caches at any time without breaking incremental builds:

```powershell
# Standalone cache & LLVM cleanup (safe and idempotent)
pwsh -File .\scripts\bootstrap-tools.ps1 -CleanCaches

# Or run cleanup automatically at the end of a build/publish
pwsh -File .\scripts\build-all.ps1 -CleanCaches
```

*(If you later change codec versions in `native/vcpkg.json` or overlays and rebuild ports from scratch, `vcpkg` re-downloads only the needed sources automatically.)*
