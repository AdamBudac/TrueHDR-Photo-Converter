# 🛠️ Developer Guide (`README-DEVELOPER.md`)

Technical guide for setting up, developing, testing, and building **TrueHDR Photo Converter (`v5.0.0`)** (`.NET 10` `C#` + **WinUI 3** + **`C++23` `TrueHDRCore.dll`**).

---

## 1. Architecture Overview

- `native/TrueHDRCore/` – C++23 native codec DLL (`include/truehdr_core.h`, `src/{common,color_math,iso21496}.hpp`, `src/{png_io,jpeg_encoder,avif_encoder,heic_encoder,jxl_encoder,exr_encoder,truehdr_api}.cpp`, `tests/core_smoke_test.cpp`). Zero Python, zero FFmpeg, and zero external CLI dependencies.
- `native/vcpkg.json` & `native/triplets/x64-windows-portable.cmake` – Pinned static release builds (`/MD` CRT) of `libpng`, `libjpeg-turbo`, `libavif` (`aom` + `dav1d`), `libjxl`, `OpenEXR` (`openjph` + `imath`), `lcms2`, `libde265`, plus CMake FetchContent `google/libultrahdr v2.0.2`.
- `native/vcpkg-overlays/` – Two custom port overlays:
  - `x265/` – Builds multi-bit-depth **8-bit + 10-bit AVX2 SIMD `x265 4.3`** merged into a unified `x265-static.lib` (with quoted NASM include paths for spaces in directories).
  - `libheif/` – Patches `libheif 1.23.7` (`encoder_x265.cc` for pure HW-decodable HEVC `Main`/`Main 10` profiles + `tmap_extension.inc` adding ISO/IEC 23008-12 `heif_context_add_tmap_gain_map`).
- `src/TrueHDR.Core/` – Headless `.NET 10` class library (`Models/`, `Services/`, `Cli/`):
  - `PngMetadataInspector.cs` – Header-only PNG chunk scanner (`cICP`, ICC `cicp`, `cLLI`/`mDCV`, `iCCP`, `sRGB`) for real HDR detection without decoding pixels.
  - `FileClassifier.cs` & `FileRenamer.cs` – Metadata-first classification with filename fallback, Color/B&W (`_BW`) grouping, and 64-bit counter (`0`–`999,999,999,999`) + Auto/Manual zerofill planning.
  - `NativeCodecBridge.cs` & `OutOfProcessCodecEngine.cs` – Source-generated `[LibraryImport]` bridge plus hidden child worker process (`--worker-loop --parent-pid <pid>`, UTF-8 without BOM JSON IPC) enabling `< 50 ms` instant cancellation.
  - `ConversionPipeline.cs` & `BatchProcessor.cs` – Atomic `Tempfile_*` writes, 2-attempt retry, per-output live progress (`ProgressStage`, `CurrentOutput`, `CurrentOutputFile`), and structured logs.
  - `SettingsStore.cs` & `UpdateChecker.cs` – Split `settings_app.ini` / `settings_data.cfg` persistence and GitHub Pages / Releases version checker.
- `src/TrueHDRPhotoConverter/` – WinUI 3 Fluent Design Windows 11 desktop host (`Program.cs`, `App.xaml`, `MainWindow.xaml/.cs`, `Services/{LocalizationService,NativeFolderPicker}.cs`, `Views/SummaryDialog.cs`).
- `tests/TrueHDR.Core.Tests/` – xUnit unit, PNG metadata, cancellation, and full 15-output native DLL interop pipeline tests.
- `web/` & `.github/workflows/pages.yml` – Zero-build static GitHub Pages website (`index.html`, `styles.css`, `app.js`, `assets/`, `.nojekyll`) plus `web/version.json` consumed by `UpdateChecker.cs` and deployed automatically via GitHub Actions (`Settings → Pages → Source: GitHub Actions`).

---

## 2. Local Setup & Build — Zero Global Visual Studio Needed

All developer tools live locally inside gitignored `.tools/`:

1. **Bootstrap local toolchain (first time only):**
   ```powershell
   pwsh -File .\scripts\bootstrap-tools.ps1
   ```
   Installs `.tools/dotnet/` (`.NET 10 SDK`), `.tools/msvc/` (portable `MSVC 14.44` + `Windows 11 SDK 26100` + `vcvars` shims), `.tools/cmake/`, `.tools/ninja/`, `.tools/nasm/`, `.tools/vcpkg/`, and configures same-drive `.tools/nuget/` cache (required so WinUI `makepri.exe` avoids cross-drive `PRI252` errors).
2. **Build everything + run C++23 & xUnit tests:**
   ```powershell
   pwsh -File .\scripts\build-all.ps1
   ```
3. **Build + publish portable self-contained WinUI 3 release (`dist/TrueHDRPhotoConverter/`):**
   ```powershell
   pwsh -File .\scripts\build-all.ps1 -Publish
   ```
4. **Interactive shell development (optional):**
   ```powershell
   . .\scripts\use-tools-env.ps1
   dotnet test .\tests\TrueHDR.Core.Tests\TrueHDR.Core.Tests.csproj -c Release -p:Platform=x64
   ```
