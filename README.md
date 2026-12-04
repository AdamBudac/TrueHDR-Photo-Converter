# TrueHDR Photo Converter

**English** | [Slovenčina](./docs/README-SK.md) | [Čeština](./docs/README-CZ.md)

**Website:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

High-performance native **Windows 11** desktop GUI and headless CLI automation tool (**`v5.0.0`**) for classifying, renaming, and converting SDR (8-bit sRGB) and True HDR (16-bit Rec.2020 PQ) PNG photographic exports into modern next-generation formats: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)**, and **OpenEXR (HDR)**.

Built natively on **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica backdrop) backed by a custom **`C++23` static codec engine (`TrueHDRCore.dll`)** compiled directly from official C/C++ libraries (`libpng`, `libjpeg-turbo`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) — **zero Python, zero FFmpeg, and zero external CLI subprocesses**.

---

## Key Features

- **Real PNG HDR Metadata Detection + Non-Destructive Pipeline:**
  - Automatically classifies SDR vs. HDR PNG inputs from **real PNG color metadata first** (`cICP` PQ/HLG, embedded ICC `cicp`/PQ/HLG profile, `cLLI`/`mDCV` — works seamlessly with Lightroom exports and HDRFrame screenshots even without `_HDR` in filenames), falling back to `_HDR` filename suffixes when color metadata is absent, while preserving Color / Black & White (`_BW`) classification.
  - Non-destructive workflow: original input PNG files are never modified; all renamed copies and encoded outputs are written safely inside `output/`.
- **Modern Windows 11 Compact 2×2 UI:**
  - Clean 2×2 card dashboard (**Settings** | **Name**, **Codecs and quality** | **SDR/HDR output**) plus **Processing** with a single dynamic action button (blue **Process images** → red **Stop** with Yes/No confirmation, instant `< 50 ms` out-of-process worker abort, and automatic deletion of unfinished temp files).
  - Dual live progress tracking (`[x/y | a/b] Processing HDR: source.png | current_output.ext`), automatic `FileSystemWatcher` + Refresh button, automatic DPI-aware window height fitting (`1280×720` minimum, maximized on `< 1080p` displays), hover mouse-wheel editing on numeric inputs & dropdowns, and Wintoys-style compact icon sidebar (`Converter`, `Check for Updates`, `Help`, `About`, `Application Settings`).
  - Live **English / Slovenčina / Čeština** localization and **Light / Dark / System** themes without restarting, with split persistence (`settings_app.ini` + `settings_data.cfg`).
- **Full Native C++23 Codec Suite (`TrueHDRCore.dll`, Strict `4:2:0` Subsampling):**
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB (`libjpeg-turbo 3.2.1`) and single-pass ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) with true image peak headroom, `offset = 1/64` precision gain maps, strict `4:2:0` base & gain map, single JPEG encode, and zero duplicate APP2 markers.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Multi-threaded `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 tile grid for fast parallel decoding, pure CICP `9/16/9` on 10-bit PQ, and native in-memory ISO 21496-1 `tmap` Gain Map (`4:2:0` base + `4:2:0` gain map, both SDR-first & Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Custom `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8-bit + 10-bit AVX2 SIMD) with **512×512 grid tiling** (multi-threaded decode compatible), explicit container `colr(nclx)` (`1/13/1` SDR, `9/16/9` limited-range HDR PQ), pure GPU hardware-decodable **HEVC `Main` (`profile_idc=1`)** and **`Main 10` (`profile_idc=2`, never RExt)**, plus native ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`-SF` & `-HF`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Lossy VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) via `libjxl 0.13.0` with `RGB_D65_202_Rel_PeQ` signaling and native ISO 21496-1 **`jhgm` Gain Map box** (`-SF` & `-HF`).
  - **EXR (HDR only, `_HDR.exr`):** Native `OpenEXR 3.5.5` linear 16-bit half-float encoder (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`) supporting all 14 official compressions (default `LJ2K` HTJ2K), triggered independently of `HDR/PQ` and `HDR/GainMap`.
- **Standardized Suffix & Batch Renaming Engine:**
  - SDR Color: `[Prefix][Number].[ext]` · SDR B&W: `_BW`
  - HDR/PQ: `_HDR-PQ` / `_BW_HDR-PQ` · HDR/GainMap SDR-first: `_HDR-GM-SF` / `_BW_HDR-GM-SF` · HDR/GainMap HDR-first: `_HDR-GM-HF` / `_BW_HDR-GM-HF` · HDR EXR/Source: `_HDR` / `_BW_HDR`
  - Prefix, automatic `Add space` separator (`space_after_prefix`), 64-bit starting counter (`0`–`999,999,999,999`), auto/manual zero-fill (`1`–`99` digits), and single-line live preview.
- **Fault-Tolerant Execution & Reporting:** Per-step retry (up to 2 attempts), automatic partial-file cleanup, failure isolation across codecs, modal summary dialog with localized human-readable elapsed duration, and structured run logs.

---

## Quick Start

No global Visual Studio or .NET SDK installation is needed — everything bootstraps locally inside gitignored `.tools/`:

```powershell
# 1. One-time local toolchain bootstrap (.NET 10, portable MSVC 14.44 + Win11 SDK, CMake, Ninja, NASM, vcpkg)
pwsh -File .\scripts\bootstrap-tools.ps1

# 2. Build C++23 TrueHDRCore.dll, WinUI 3 app, run all tests, and publish portable release to dist/
pwsh -File .\scripts\build-all.ps1 -Publish

# 3. Launch WinUI 3 GUI
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe

# Or run headless CLI mode
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --cli --input ./photos --overwrite
```

---

## Project Structure

```text
├── native/
│   ├── TrueHDRCore/             – C++23 native codec DLL (libpng, libjpeg-turbo, libultrahdr, libavif, libheif, libjxl, OpenEXR, lcms2)
│   ├── triplets/                – Portable x64-windows-portable vcpkg triplet
│   └── vcpkg-overlays/          – Multi-bit-depth x265 (8+10-bit AVX2) & libheif (tmap + Main 10) port overlays
├── src/
│   ├── TrueHDR.Core/            – Headless .NET 10 domain library, PNG metadata inspector, P/Invoke bridge, IPC worker, pipeline & CLI
│   └── TrueHDRPhotoConverter/   – WinUI 3 (WindowsAppSDK 2.7) Fluent Design desktop application
├── tests/TrueHDR.Core.Tests/    – xUnit unit, metadata, cancellation & full native DLL interop test suite
├── scripts/                     – bootstrap-tools.ps1, use-tools-env.ps1, build-all.ps1
├── web/                         – Static GitHub Pages website (index.html, styles.css, app.js, version.json, assets/)
├── .github/workflows/pages.yml  – GitHub Actions workflow deploying web/ to GitHub Pages
├── dist/                        – Self-contained portable WinUI 3 release & win-x64 ZIP (gitignored)
├── .tools/                      – Project-local portable dev toolchain (gitignored)
├── docs/                        – Unified living documentation (EN/SK/CZ), specs, research & changelog
└── TrueHDRPhotoConverter.slnx   – .NET 10 solution file
```

---

## Documentation

- **[User Guide (EN)](./docs/README-USER.md)** · [Slovenčina](./docs/README-USER-SK.md) · [Čeština](./docs/README-USER-CZ.md) – End-user installation and usage guide
- **[Developer Guide (EN)](./docs/README-DEVELOPER.md)** – Local `.tools/` bootstrap, C++23/vcpkg overlays, `.NET 10`/WinUI 3 build & test workflows
- **[Product Specification (EN)](./docs/SPEC.md)** – Functional specification, PNG metadata detection, strict `4:2:0` policy, GainMap (`tmap`/`jhgm`/HDR-first) & encoding rules
- **[Tech Stack & Dependencies (EN)](./docs/TECH-STACK.md)** – Pinned native C/C++ libraries and `.NET 10`/WinUI 3 packages
- **[AI Agent Context (EN)](./docs/README-AI-AGENT.md)** – Code map, build gotchas, and non-negotiable invariants
- **[Implementation Plan (SK)](./docs/IMPLEMENTATION_PLAN.md)** – Milestone tracking and verified results
- **[Open Issues / Audit (SK)](./docs/AUDIT.md)** – Living issue tracker (`AUD-XXX`)
- **[Technical Research (SK)](./docs/RESEARCH.md)** – Codec research, HEVC `Main 10` fix, `tmap`/`jhgm` binary specs, and benchmarks
- **[Changelog (SK)](./docs/CHANGELOG.md)** – Verified history of changes
