# AGENTS.md — TrueHDR Photo Converter

## 1. Project Overview

- **Name:** `TrueHDR Photo Converter` (`TrueHDR-Photo-Converter`, `v5.1.1`)
- **Purpose:** Native Windows 11 desktop GUI and headless CLI automation tool for classifying, renaming, and converting SDR (8-bit sRGB / Display P3 / Adobe RGB) and True HDR (16-bit Rec.2020 PQ / HLG) PNG photographic exports into JPEG, Ultra HDR JPEG, JPEG XL (PQ & `jhgm` Gain Map), HEIC (PQ & `tmap` Gain Map), AVIF (PQ & Gain Map), and linear HDR OpenEXR.
- **Architecture:** `.NET 10` (`C#`) + **WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Mica / Fluent Design) UI + native **`C++23` `TrueHDRCore.dll`** compiled directly from official static C/C++ codec libraries via `vcpkg` + CMake (**zero FFmpeg, zero external CLI subprocesses**). Supports full ISO 21496-1 Gain Maps across **JPEG, AVIF, HEIC (`tmap`), and JXL (`jhgm`)**, including both **SDR-first** (`-SF`) and **Adobe HDR-first** (`-HF`) directions.
- **UI Languages:** English, Slovak, and Czech (instant live switching in WinUI 3 without restart, defaulting to system locale with EN fallback); public documentation in English, Slovak, and Czech.

## 2. Language Policy

- **Chat & plans:** Always communicate with the user and write plans/summaries in **Slovak**.
- **English (primary technical & public source of truth):** All source code, identifiers, comments, logs, commit messages, agent files (`AGENTS.md`, `.agents/**`, `.github/instructions/**`), `README.md`, `docs/README-USER.md`, `docs/README-DEVELOPER.md`, `docs/README-AI-AGENT.md`, `docs/SPEC.md`, and `docs/TECH-STACK.md`.
- **SK / CZ public mutations:** Keep `docs/README-SK.md`, `docs/README-CZ.md`, `docs/README-USER-SK.md`, and `docs/README-USER-CZ.md` synchronized with their English sources.
- **Slovak working logs:** Keep `docs/TODO.md`, `docs/AUDIT.md`, `docs/CHANGELOG.md`, `docs/IMPLEMENTATION_PLAN.md`, and `docs/RESEARCH.md` in **Slovak**.

## 3. Core Stack

- **UI / App:** `.NET 10` (`10.0.404`, C#), **WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 MicaAlt backdrop), `[LibraryImport]` C ABI interop, `xUnit` tests
- **Native Codec Engine (`TrueHDRCore.dll` `1.1.1`):** `C++23` (hybrid portable `LLVM/clang-cl 23.1.7` + `lld-link` for SIMD/C++-heavy ports `highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr` + `TrueHDRCore.dll`, paired with `MSVC 14.44` for NASM/Meson ports `x265`, `dav1d`, `libjpeg-turbo`, `lcms`, `libheif`, `libavif`, `openexr`, etc.; CMake `4.5.1`, Ninja `1.13.2`, NASM `2.16.03`, `vcpkg`; runtime dynamic SIMD dispatch `SSE2/SSE4/AVX2/AVX3_DL/ZEN4/SPR/AVX10_2`) compiling official C/C++ libraries statically: `libpng 1.6.59`, `libjpeg-turbo 3.2.1`, `jpegli 0.12`, `libultrahdr 2.0.2`, `libavif 1.4.2` (`aom 3.15.3`, `dav1d 1.5.5`), `libheif 1.23.7` (custom overlay with `tmap` + HW-decodable HEVC `Main`/`Main 10`), `x265 4.3` (multi-bit-depth 8-bit + 10-bit AVX2 SIMD overlay), `libde265 1.1.3`, `libjxl 0.13.0` (with ISO 21496-1 `jhgm` box), `OpenEXR 3.5.5` (`openjph 0.32.0`, `imath 3.2.3`), `lcms2 2.19.1`
- **Local Toolchain (`.tools/`, gitignored):** 100% project-local portable `.NET 10 SDK`, portable `LLVM/clang-cl 23.1.7`, portable `MSVC 14.44` + `Windows 11 SDK 26100`, `CMake`, `Ninja`, `NASM`, `vcpkg`, and same-drive `.tools/nuget` cache — zero global Visual Studio installation required.
- **Full Approved Stack & Tooling:** [`docs/TECH-STACK.md`](./docs/TECH-STACK.md)

## 4. Key Commands

- **Bootstrap local `.tools/` toolchain (first time only):** `pwsh -File .\scripts\bootstrap-tools.ps1`
- **Activate local toolchain in shell:** `. .\scripts\use-tools-env.ps1`
- **Build C++23 core + WinUI 3 app + run all native & xUnit tests:** `pwsh -File .\scripts\build-all.ps1`
- **Build + publish portable self-contained app (`dist/TrueHDRPhotoConverter/`):** `pwsh -File .\scripts\build-all.ps1 -Publish`
- **Run WinUI 3 GUI:** `.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe`
- **Run Native CLI:** `.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --cli --input ./photos --overwrite`

## 5. Architecture & Code Map

- `native/TrueHDRCore/` — C++23 native codec DLL (`include/truehdr_core.h`, `src/*.cpp`, `tests/core_smoke_test.cpp`)
- `native/vcpkg-overlays/` — Custom `jpegli` (`google/jpegli` standalone overlay), `x265` (8+10-bit AVX2 SIMD), and `libheif` (`tmap` ISO 21496-1 + pure `Main`/`Main 10`) port overlays
- `src/TrueHDR.Core/` — Headless `.NET 10` domain library (`Models/`, `Services/` including `PngMetadataInspector`, `FileClassifier`, `FileRenamer`, `ConversionPipeline`, `BatchProcessor`, `OutOfProcessCodecEngine`, `NativeCodecBridge`, `SettingsStore`, `UpdateChecker`, plus `Cli/CliRunner.cs`) with zero UI dependencies
- `src/TrueHDRPhotoConverter/` — WinUI 3 Windows 11 desktop app (`Program.cs`, `App.xaml`, `MainWindow.xaml/.cs` with MicaAlt backdrop, Wintoys-style 3-layer shell & compact 48 px icon rail, 2×2 compact Converter dashboard + single dynamic Process/Stop button, auto content-height fit, Light/Dark theme, live EN/SK/CZ i18n, Help/About/Updates/Settings views, `Services/{LocalizationService,NativeFolderPicker}.cs`, `Views/SummaryDialog.cs`)
- `tests/TrueHDR.Core.Tests/` — xUnit unit + metadata inspection + cancellation + full native DLL interop pipeline tests
- `scripts/` — `bootstrap-tools.ps1`, `use-tools-env.ps1`, `build-all.ps1`
- `web/` & `.github/workflows/pages.yml` — Static GitHub Pages landing site (`index.html`, `styles.css`, `app.js`, `version.json`, `.nojekyll`, `assets/`) deployed via GitHub Actions (`upload-pages-artifact` + `deploy-pages`)
- Detailed code map and gotchas: [`docs/README-AI-AGENT.md`](./docs/README-AI-AGENT.md)

## 6. Non-Negotiable Project Invariants

1. **Non-destructive:** Never modify or overwrite original user input files; always work on copies in `output/`.
2. **PNG-only inputs, metadata-first HDR detection & color-space normalization:** Accept `.png` inputs only. Detect SDR vs HDR primarily from real PNG header metadata (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profile, `cLLI`/`mDCV` vs `sRGB`/SDR), falling back to `_HDR` filename suffix when color metadata is absent, while preserving Color vs B&W (`_BW`) classification and recognizing existing `_SDR`/`_BW_SDR` inputs. Auto-normalize non-canonical PNG spaces (Display P3 / Adobe RGB SDR → sRGB via 16-bit `lcms2`; BT.2100 HLG / Display P3 PQ / BT.709 PQ HDR → Rec.2020 PQ analytically) with 0% overhead fast-path on canonical sRGB & Rec.2020 PQ.
3. **UI responsiveness & instant cancellation:** Never block the WinUI 3 UI thread; run native encoding via `OutOfProcessCodecEngine` (`--worker-loop`) so confirmed Stop aborts in-flight native encodes immediately (< 50 ms) and deletes unfinished `Tempfile_*` files.
4. **Strict `4:2:0` chroma subsampling & adaptive Gain Maps:** Use strict `4:2:0` for BOTH base photos AND all 3-channel Gain Maps in JPEG, AVIF, and HEIC (JXL uses native XYB with `sRGB` transfer on the gain map). Never switch Gain Maps to 4:4:4. For `Q < 100`, downscale Gain Maps 1/2 linearly (`ceil(W/2) × ceil(H/2)` via float32 `log2` 2×2 box average before min/max) with `compute_gain_map_quality(Q)` (`[80..99]→Q-10`, `[75..79]→70`, `[15..74]→Q-5`, `[10..14]→10`, `[0..9]→Q`); at `Q = 100`, keep full 1:1 resolution + `Q_gm = 100` (lossless Modular in JXL).
5. **Color & HDR fidelity:**
   - **Ultra HDR JPEG:** Single-pass ISO 21496-1 Gain Map with `offset = 1/64`, real image peak headroom (`max(205, peak) / 203`, never hardcoded `49.26`), single JPEG encode of SDR base, zero duplicate APP2 markers.
   - **HEIC:** Always write explicit container `colr(nclx)` (`1/13/1` SDR, `9/16/9` HDR PQ), omit conflicting PNG ICC, use `512×512` grid tiling when dimension > 512, `full_range_flag = 0` on 10-bit PQ, and emit pure HW-decodable HEVC `Main` (`profile_idc=1`) / `Main 10` (`profile_idc=2`, never `RExt` `profile_idc=4`).
   - **AVIF:** `4×4` tile grid (`tilelog2=(2, 2)`), pure CICP `colr(nclx)` (`9/16/9` on 10-bit PQ, `1/13/1` full on SDR, zero redundant `colr(prof)` ICC).
   - **Gain Map Direction:** Default `sdr_first` (`_HDR-GM-SF`, compatible everywhere); optional Adobe `hdr_first` (`_HDR-GM-HF`) supported for AVIF, HEIC (`tmap`), and JXL (`jhgm`) and runnable simultaneously (Ultra HDR JPEG stays `sdr_first`).
   - **EXR:** HDR-only & independent of `HDR/PQ` and `HDR/GainMap` toggles; Rec.2020 `chromaticities` + `whiteLuminance = 203.0`, linear 16-bit half-float, default `lj2k`.
6. **Canonical Suffixes:** SDR Color (none, or optional `_SDR`), SDR B&W (`_BW`, or optional `_BW_SDR`), HDR Source/EXR (`_HDR` / `_BW_HDR`), HDR/PQ (`_HDR-PQ` / `_BW_HDR-PQ`), HDR/GainMap SDR-first (`_HDR-GM-SF` / `_BW_HDR-GM-SF`), HDR/GainMap HDR-first (`_HDR-GM-HF` / `_BW_HDR-GM-HF`). `_BW` always precedes `_SDR` and `_HDR*`.
7. **Split Config Persistence:** App preferences (`Language`, `Theme`) live in `settings_app.ini`; converter settings live in `settings_data.cfg` inside the same config directory (`data/` portable or `%APPDATA%\TrueHDRPhotoConverter\`).

## 7. Core Workspace Rules & Documentation

Detailed mandatory rules live in `.agents/rules/` (Antigravity) and `.github/instructions/` (VS Code Agent Host):

- **Clean Architecture & GUI Hygiene:** Strict layered boundaries (no reverse/circular dependencies into UI), headless-first domain logic, pragmatic SOLID/KISS/DRY/YAGNI/Fail-Fast.
- **Zero-Leakage Security:** Never read, print, or commit `.env*`, `.vscode/sftp.json`, `*.sql` dumps, or private keys.
- **Private Notes (`docs/TODO.md`):** Read-only for context. **Never autonomously implement items from `docs/TODO.md`** or edit it without explicit user instruction.
- **Git & GitHub Desktop Workflow:** Never run `git init`, `git add`, `git commit`, `git push`, `git rebase`, `git checkout`, `git reset`, create releases, or deploy without explicit user approval.
- **Evidence Over Assumptions:** Verify affected code after changes; distinguish planned vs. actually verified checks.
- **Living Docs:** Keep `README.md` (+ `-SK`, `-CZ`), `docs/README-USER.md` (+ `-SK`, `-CZ`), `docs/README-DEVELOPER.md`, `docs/README-AI-AGENT.md`, `docs/SPEC.md`, `docs/TECH-STACK.md`, `docs/AUDIT.md`, `docs/CHANGELOG.md`, `docs/IMPLEMENTATION_PLAN.md`, and `docs/RESEARCH.md` synchronized with real changes.

## 8. MCP & Skills Discipline

- Verify actually connected MCP tools in the active session before relying on them.
- Use project skills in `.agents/skills/` (`audit-workflow`, `changelog-entry`) when applicable.
