# Agent Context & Technical Notes (`README-AI-AGENT.md`)

Technical guide, architecture map, and critical gotchas for AI coding agents working in **TrueHDR Photo Converter (`v5.1.1`)**.

---

## 1. Project Domain & Non-Negotiable Invariants

- **Single Native Windows 11 Architecture:** `.NET 10` (`C#`) + `WinUI 3` (`WindowsAppSDK 2.7.0`) + native `C++23` `TrueHDRCore.dll` directly at repository root (legacy Python edition retired in `v5.0.0`).
- **Zero Data Loss:** Never overwrite original input images. All outputs are written inside `output/`.
- **PNG-Only Inputs, Metadata-First HDR Detection & Color-Space Normalization:** `FileClassifier.IsSupportedInput` accepts `.png` only. `PngMetadataInspector` inspects real PNG header chunks (`cICP` PQ/HLG, ICC `cicp`, `cLLI`/`mDCV`, `iCCP`, `sRGB`) first and falls back to `_HDR` filename suffix when color metadata is absent; `_BW` preserves Color vs. B&W sorting, and existing `_SDR`/`_BW_SDR` inputs are recognized for pairing. Non-canonical PNG spaces (Display P3/Adobe RGB SDR, HLG/P3 PQ/709 PQ HDR) are auto-normalized inside `png_io.cpp` (0% overhead fast-path for canonical sRGB & Rec.2020 PQ).
- **No Silent Failures:** Never swallow exceptions silently; always record diagnostic failures or log warnings.
- **Git Boundaries:** The user commits and pushes manually via GitHub Desktop. Never run `git init`, `add`, `commit`, `push`, `reset`, or `checkout`.
- **Private Notes (`docs/TODO.md`):** Read-only for context; NEVER edit or implement items from it without explicit instruction.
- **Strict `4:2:0` Chroma Subsampling & Adaptive Gain Map Rule:** All base photos AND all 3-channel Gain Maps in JPEG, AVIF, and HEIC MUST use `4:2:0` (never 4:4:4; JXL uses native XYB with `JXL_TRANSFER_FUNCTION_SRGB` on the gain map). For `Q < 100`, Gain Maps downscale 1/2 linearly (`ceil(W/2) × ceil(H/2)` via float32 `log2` 2×2 box average before min/max) with `compute_gain_map_quality(Q)` (`[80..99]→Q-10`, `[75..79]→70`, `[15..74]→Q-5`, `[10..14]→10`, `[0..9]→Q`). At `Q = 100`, Gain Maps keep full 1:1 resolution + `Q_gm = 100` (lossless Modular in JXL).
- **Canonical Suffixes:** SDR Color (none, or optional `_SDR`), SDR B&W (`_BW`, or optional `_BW_SDR`), `_HDR`, `_BW_HDR`, `_HDR-PQ`, `_BW_HDR-PQ`, `_HDR-GM-SF`, `_BW_HDR-GM-SF`, `_HDR-GM-HF`, `_BW_HDR-GM-HF` (`_BW` always precedes `_SDR` / `_HDR*`).
- **Split Config Files:** `settings_app.ini` (Language/Theme) + `settings_data.cfg` (Converter config) in the same settings directory, with transparent fallback read for legacy `settings.json`.
- **WinUI 3 Folder Picker Gotcha:** Never use UWP `Windows.Storage.Pickers.FolderPicker` in unpackaged WinUI 3 (crashes with WinRT broker COM exceptions). Always use `Services/NativeFolderPicker.cs` (Win32 COM `IFileOpenDialog` with `FOS_PICKFOLDERS`).

---

## 2. Critical Technical Gotchas (Verified)

1. **HEVC `Main 10 (profile_idc=2)` vs `RExt (profile_idc=4)` in `x265`:**
   - In `x265/source/encoder/level.cpp`, setting `param.totalFrames == 1` OR `param.keyframeMax <= 1` sets `intraConstraintFlag = true`, which silently forces `Profile::MAINREXT (profile_idc=4)` on 10-bit streams even with `full_range_flag = 0` and `--profile main10`.
   - Our `libheif` overlay (`native/vcpkg-overlays/libheif/portfile.cmake`) patches `encoder_x265.cc` to use `main` / `main10` with `totalFrames = 0`, `keyframeMax = 250`, `bframes = 0`, `lookaheadDepth = 0`, `bRepeatHeaders = 1` — guaranteeing pure GPU HW-decodable `Main (idc=1)` and `Main 10 (idc=2)`.
2. **Multi-bit-depth `x265 4.3` & Spaces in Repo Path:**
   - Default vcpkg `x265` builds 8-bit only. `native/vcpkg-overlays/x265/` builds 10-bit AVX2 first, then 8-bit linked to 10-bit, merges via `lib.exe`, and quotes `-I"${CMAKE_CURRENT_SOURCE_DIR}/../common/x86/"` in `CMakeASM_NASMInformation.cmake` so spaces in Windows paths do not break NASM.
3. **ISO 21496-1 `tmap` (HEIF/AVIF) vs `jhgm` (JXL) Binary Payload:**
   - HEIF `tmap` (and AVIF `tmap`) prepends a leading `uint8 version = 0` byte before the ISO 21496-1 `GainMapMetadata` block; JXL `jhgm` does **NOT** (it begins directly with `u8 jhgm_version=0`, `be16 meta_sz`, then `GainMapMetadata` without extra `tmap` byte, `u8 ce_sz`, JXL LSB-first `ColorEncoding`, `be32 alt_icc_sz`, naked JXL gain map codestream).
   - `vcpkg`'s `libjxl` omits `extras/gain_map.cc` from `jxl.lib`, so `jxl_encoder.cpp` serializes `jhgm` byte-for-byte per `libjxl 0.13.0/lib/extras/gain_map.cc` and embeds it via `JxlEncoderAddBox(enc, "jhgm", ...)`.
4. **Static `libultrahdr` CRT Mismatch:**
   - `CMakeLists.txt` forces `MSVC_RUNTIME_LIBRARY` `/MD` on `uhdr-static`, `core`, and `image_io` targets from FetchContent to match the `x64-windows-portable` triplet.
5. **WinUI 3 Without Global Visual Studio:**
   - `TrueHDRPhotoConverter.csproj` uses `Microsoft.WindowsAppSDK 2.7.0` + `Microsoft.Windows.SDK.BuildTools.MSIX 1.7.261201100` + `DISABLE_XAML_GENERATED_MAIN`.
   - `NUGET_PACKAGES` MUST point to same-drive `.tools/nuget/` (configured automatically by `scripts/use-tools-env.ps1`) so `makepri.exe` never fails with cross-drive `PRI252` errors between `C:` and `D:`.
6. **Out-of-Process Worker UTF-8 BOM Pitfall:**
   - Never use `Encoding.UTF8` (which emits a 3-byte `0xEF 0xBB 0xBF` BOM on the first write!) for redirected stdin/stdout JSON IPC in `OutOfProcessCodecEngine` / `EncodeWorkerHost`. Always use `EncodeWorkerHost.Utf8NoBom` (`new UTF8Encoding(false)`).
7. **WinUI 3 `ContentDialog` Button Style Pitfall:**
   - Never override `PrimaryButtonStyle` with a custom `MinWidth` when `DefaultButton = Primary`, because `ContentDialog`'s `PrimaryAsDefaultButton` `VisualState` replaces `PrimaryButton.Style` with `{StaticResource AccentButtonStyle}` and causes a width jump on click. Lock `ContentDialogMinWidth` = `ContentDialogMaxWidth` + `panel.Width` instead and leave native button styles untouched.
8. **Publish File-Lock Check:**
   - Check `Get-Process -Name 'TrueHDRPhotoConverter'` before wiping/publishing `dist/TrueHDRPhotoConverter/`, because an open GUI window locks `clrjit.dll`.
9. **`jpegli` Coexistence & Baseline Mode:**
   - `jpegli` was separated from `libjxl` in v0.12+; our `native/vcpkg-overlays/jpegli/` overlay builds standalone `google/jpegli` against vcpkg's `<jpeglib.h>` (`JPEG_LIB_VERSION=62`) and exports `jpegli_*` symbols, preventing any ABI or symbol conflict with `libjpeg-turbo` (`jpeg_*`) or `libjxl` (`namespace jpegli`).
   - `jpegli` defaults to progressive level 2 (`SOF2`); `jpeg_encoder.cpp` MUST explicitly call `jpegli_set_progressive_level(&cinfo, 0)` + `jpegli_set_quality(&cinfo, q, TRUE)` + `cinfo.write_JFIF_header = TRUE` to guarantee strict 8-bit `4:2:0` `SOF0` Baseline + optimized Huffman output.
10. **Hybrid `clang-cl` + `MSVC` Build, Pruned LLVM & Pure Runtime SIMD Dispatch:**
   - `native/triplets/x64-windows-portable.cmake` compiles SIMD/C++-heavy ports (`highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr`) and `TrueHDRCore.dll` with portable `.tools/llvm/bin/clang-cl.exe` (`23.1.7`) + `lld-link`, while keeping NASM/Meson ports and `openexr` (`x265`, `dav1d`, `libjpeg-turbo`, `lcms`, `libheif`, `libavif`, `openexr`, etc. — `OpenEXRCore` uses unattributed MSVC-style SSE4.1/AVX2 intrinsics, while HTJ2K `openjph` + `imath` compile with `clang-cl`) on portable `MSVC 14.44` — 100% ABI-compatible (`/MD`).
   - **Never** pass static `-mavx512*` / `/arch:AVX512` globally (would SIGILL on AVX2 CPUs). Rely on Highway/codec runtime dynamic dispatch (`SSE2/SSE4/AVX2/AVX3_DL/ZEN4/SPR/AVX10_2`).
   - `scripts/bootstrap-tools.ps1` automatically deletes downloaded archives and prunes `.tools/llvm/` (`~3.98 GB → ~305 MB`, keeping the 8 needed binaries + `lib/clang/`). Keep `CMAKE_CXX_SCAN_FOR_MODULES=OFF` in `CMakeLists.txt`, `clang-cl-toolchain.cmake`, and `build-all.ps1` so CMake 4.5+ never invokes pruned `clang-scan-deps.exe` for C++23 standard library modules. Use `scripts/bootstrap-tools.ps1 -CleanCaches` (or `build-all.ps1 -CleanCaches`) to also wipe `.tools/vcpkg/{buildtrees,packages,downloads}`.
11. **`SdrSuffixEnabled` & `AppSettings.Clone()`:**
   - `BatchProcessor.RunAsync` clones `AppSettings` before running; any new setting MUST be copied in `AppSettings.Clone()` AND serialized/parsed in `SettingsStore`. `FileClassifier.Classify` MUST strip `_SDR` / `_BW_SDR` for SDR files (while keeping `_SDR` on HDR-metadata files to prevent collisions) so `FindPairedSdrPng` never breaks when copied SDR PNGs are named `*_SDR.png`.

---

## 3. Source Code Map

| Path | Responsibility |
|---|---|
| `native/TrueHDRCore/include/truehdr_core.h` | Stable C ABI contract exported by `TrueHDRCore.dll` |
| `native/TrueHDRCore/src/color_math.hpp` | PQ EOTF/OETF, BT.2100 HLG OETF/OOTF, Display P3/BT.709 ↔ Rec.2020 matrices, auto tone-mapper, Rec.2020/sRGB ICC |
| `native/TrueHDRCore/src/iso21496.hpp` | Unified ISO 21496-1 Gain Map math (`offset=1/64`, 1/2 log2 box downsample + `compute_gain_map_quality`, SDR-first & HDR-first) + bitstream |
| `native/TrueHDRCore/src/png_io.cpp` | `libpng 1.6.59` 8/16-bit PNG loader + `cICP`/`sRGB`/`gAMA`/`cHRM`/`iCCP`/`eXIf`/`iTXt` extraction + SDR/HDR color-space normalization |
| `native/TrueHDRCore/src/*_encoder.cpp` | Native `jpeg`, `avif` (pure `nclx`), `heic` (`tmap`), `jxl` (`jhgm`), and `exr` encoders |
| `native/TrueHDRCore/tests/core_smoke_test.cpp` | Native C++23 smoke, gain map resolution/curve, HLG/P3 math & container box verifier (`grid`, `profile_idc`, `tmap`, `jhgm`, `APP2`, `nclx`) |
| `src/TrueHDR.Core/Services/PngMetadataInspector.cs` | Fast header-only PNG HDR detector & structured `InspectColorInfo` (`cICP`, ICC `cicp`, `cLLI`/`mDCV`, `iCCP`, `sRGB`) |
| `src/TrueHDR.Core/Services/FileClassifier.cs` | Metadata-first PNG classification + `_HDR`/`_SDR` normalization + Color/B&W (`_BW`) grouping + `GetTargetSuffix` / `SdrOutputStem` |
| `src/TrueHDR.Core/Services/FileRenamer.cs` | Deterministic copy/rename planner (`long` counter up to `999,999,999,999`, Auto/Manual zerofill, optional `_SDR` suffix) |
| `src/TrueHDR.Core/Services/NativeCodecBridge.cs` | Source-generated `[LibraryImport]` bridge to `TrueHDRCore.dll` |
| `src/TrueHDR.Core/Services/OutOfProcessCodecEngine.cs` | Isolated hidden child worker (`--worker-loop`, zero-BOM UTF-8 JSON IPC, `< 50 ms` Stop abort) |
| `src/TrueHDR.Core/Services/ConversionPipeline.cs` | Codec routing, SDR-first/HDR-first dispatch, per-output start/finish progress, retry & partial cleanup |
| `src/TrueHDR.Core/Services/BatchProcessor.cs` | Non-destructive folder pipeline, PNG color-space normalization logging & structured logs |
| `src/TrueHDR.Core/Services/SettingsStore.cs` | Split `settings_app.ini` + `settings_data.cfg` persistence (with legacy `settings.json` fallback) |
| `src/TrueHDR.Core/Services/UpdateChecker.cs` | GitHub static JSON / Releases API version checker (`v5.1.1`) |
| `src/TrueHDR.Core/Cli/CliRunner.cs` | Headless CLI parser (`--cli`, `--input`, `--gm-direction`, `--jpeg-encoder`, `--sdr-suffix`, `--no-sdr-suffix`, `--overwrite`, `--version`) |
| `src/TrueHDRPhotoConverter/MainWindow.xaml/.cs` | WinUI 3 Fluent Design / MicaAlt 3-layer shell, 2×2 dashboard, single dynamic Process/Stop button, auto window height, live EN/SK/CZ & Light/Dark themes |
| `src/TrueHDRPhotoConverter/Services/{LocalizationService,NativeFolderPicker}.cs` | Live EN/SK/CZ i18n, pluralized duration formatting & Win32 COM `IFileOpenDialog` picker |
| `src/TrueHDRPhotoConverter/Views/SummaryDialog.cs` | Fixed-width modal summary dialog with identical native rounded buttons |
| `tests/TrueHDR.Core.Tests/` | xUnit unit, PNG metadata, cancellation & full end-to-end native DLL interop tests |
| `scripts/{bootstrap-tools,use-tools-env,build-all}.ps1` | Project-local `.tools/` bootstrap, shell activation & one-command build/test/publish (+ portable ZIP) |
| `web/` & `.github/workflows/pages.yml` | Static GitHub Pages website (`index.html`, `styles.css`, `app.js`, `version.json`, `assets/`) + Actions deploy workflow |
