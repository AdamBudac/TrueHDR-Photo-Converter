# TrueHDR Photo Converter

**English** | [Slovenčina](./docs/README-SK.md) | [Čeština](./docs/README-CZ.md)

**Website:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

High-performance native **Windows 11** desktop GUI and headless CLI automation tool (**`v5.1.0`**) for classifying, renaming, and converting SDR (8-bit sRGB / Display P3 / Adobe RGB) and True HDR (16-bit Rec.2020 PQ / HLG) PNG photographic exports into modern next-generation formats: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)**, and **OpenEXR (HDR)**.

Built natively on **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica backdrop) backed by a custom **`C++23` static codec engine (`TrueHDRCore.dll` `1.1.0`)** compiled with a hybrid **LLVM `clang-cl 23.1.7` + `MSVC 14.44`** toolchain directly from official C/C++ libraries (`libpng`, `libjpeg-turbo`, `jpegli`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) with pure runtime dynamic SIMD dispatch (`SSE2`/`SSE4`/`AVX2`/`AVX3_DL`/`ZEN4`/`SPR`/`AVX10_2`) — **zero Python, zero FFmpeg, and zero external CLI subprocesses**.

---

## Key Features

- **Real PNG HDR Metadata Detection, Color-Space Normalization & Non-Destructive Pipeline:**
  - Automatically classifies SDR vs. HDR PNG inputs from **real PNG color metadata first** (`cICP` PQ/HLG, embedded ICC `cicp`/PQ/HLG profile, `cLLI`/`mDCV` — works seamlessly with Lightroom exports and HDRFrame screenshots even without `_HDR` in filenames), falling back to `_HDR` filename suffixes when color metadata is absent, while preserving Color / Black & White (`_BW`) classification and recognizing existing `_SDR` / `_BW_SDR` inputs for pairing.
  - **Automatic input PNG color-space normalization:** 0% overhead fast-path for canonical sRGB & Rec.2020 PQ PNGs; non-sRGB SDR PNGs (Display P3, Adobe RGB, ProPhoto) are normalized via 16-bit `lcms2` to canonical sRGB, and HLG / Display P3 PQ / BT.709 PQ HDR PNGs are analytically normalized to Rec.2020 PQ (with clear informational logging in `BatchProcessor`).
  - Non-destructive workflow: original input PNG files are never modified; all renamed copies and encoded outputs are written safely inside `output/`.
- **Modern Windows 11 Compact 2×2 UI:**
  - Clean 2×2 card dashboard (**Settings** | **Name**, **Codecs and quality** | **SDR/HDR output**) plus **Processing** with a single dynamic action button (blue **Process images** → red **Stop** with Yes/No confirmation, instant `< 50 ms` out-of-process worker abort, and automatic deletion of unfinished temp files).
  - Dual live progress tracking (`[x/y | a/b] Processing HDR: source.png | current_output.ext`), automatic `FileSystemWatcher` + Refresh button, automatic DPI-aware window height fitting (`1280×720` minimum, maximized on `< 1080p` displays), hover mouse-wheel editing on numeric inputs & dropdowns, and Wintoys-style compact icon sidebar (`Converter`, `Check for Updates`, `Help`, `About`, `Application Settings`).
  - Live **English / Slovenčina / Čeština** localization and **Light / Dark / System** themes without restarting, with split persistence (`settings_app.ini` + `settings_data.cfg`).
- **Full Native C++23 Codec Suite (`TrueHDRCore.dll` `1.1.0`, Strict `4:2:0` Subsampling & Adaptive Gain Maps):**
  - **Adaptive ISO 21496-1 Gain Maps (JPEG, AVIF, HEIC, JXL):** Always 3-channel (`4:2:0` in JPEG/AVIF/HEIC, XYB with `sRGB` transfer in JXL). For **`Q < 100`**, Gain Maps downscale to **1/2 linear resolution** (`ceil(W/2) × ceil(H/2)` via 2×2 box average in float32 `log2` space before min/max) with a smooth quality curve (`[80..99] → Q−10`, `[75..79] → 70`, `[15..74] → Q−5`, `[10..14] → 10`, `[0..9] → Q`) for ~3–5× smaller Gain Maps at visually identical HDR. At **`Q = 100`**, Gain Maps keep **full 1:1 resolution + `Q_gm = 100`** (lossless Modular in JXL).
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB `SOF0` Baseline with optimized Huffman and selectable encoder (**`libjpeg-turbo 3.2.1`** default for cleanest gradients, or **`jpegli 0.12`** for ~20–30% smaller files on textured scenes), plus single-pass ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) with true image peak headroom, `offset = 1/64` precision gain maps, strict `4:2:0` base & gain map, single JPEG encode, and zero duplicate APP2 markers.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Multi-threaded `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 tile grid for fast parallel decoding, pure CICP `colr(nclx)` (`1/13/1` full on SDR with no redundant ICC bloat, `9/16/9` on 10-bit PQ), and native in-memory ISO 21496-1 `tmap` Gain Map (`4:2:0` base + `4:2:0` gain map, both SDR-first & Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Custom `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8-bit + 10-bit AVX2 SIMD) with **512×512 grid tiling** (multi-threaded decode compatible), explicit container `colr(nclx)` (`1/13/1` SDR, `9/16/9` limited-range HDR PQ), pure GPU hardware-decodable **HEVC `Main` (`profile_idc=1`)** and **`Main 10` (`profile_idc=2`, never RExt)**, plus native ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`-SF` & `-HF`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Lossy VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) via `libjxl 0.13.0` (compiled with `clang-cl` + Highway AVX-512/AVX10.2 dynamic dispatch) with `RGB_D65_202_Rel_PeQ` signaling and native ISO 21496-1 **`jhgm` Gain Map box** (`-SF` & `-HF`).
  - **EXR (HDR only, `_HDR.exr`):** Native `OpenEXR 3.5.5` linear 16-bit half-float encoder (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`) supporting all 14 official compressions (default `LJ2K` HTJ2K), triggered independently of `HDR/PQ` and `HDR/GainMap`.
- **Standardized Suffix & Batch Renaming Engine:**
  - SDR Color: `[Prefix][Number].[ext]` (or optional **`_SDR`**) · SDR B&W: `_BW` (or optional **`_BW_SDR`**) — toggleable via **Add `_SDR` suffix** (`sdr_suffix_enabled=false` default, CLI `--sdr-suffix` / `--no-sdr-suffix`)
  - HDR/PQ: `_HDR-PQ` / `_BW_HDR-PQ` · HDR/GainMap SDR-first: `_HDR-GM-SF` / `_BW_HDR-GM-SF` · HDR/GainMap HDR-first: `_HDR-GM-HF` / `_BW_HDR-GM-HF` · HDR EXR/Source: `_HDR` / `_BW_HDR`
  - Prefix, automatic `Add space` separator (`space_after_prefix`), 64-bit starting counter (`0`–`999,999,999,999`), auto/manual zero-fill (`1`–`99` digits), and single-line live preview.
- **Fault-Tolerant Execution & Reporting:** Per-step retry (up to 2 attempts), automatic partial-file cleanup, failure isolation across codecs, modal summary dialog with localized human-readable elapsed duration, and structured run logs.

---

## Quick Start

No global Visual Studio or .NET SDK installation is needed — everything bootstraps locally inside gitignored `.tools/`:

```powershell
# 1. One-time local toolchain bootstrap (.NET 10, portable MSVC 14.44 + Win11 SDK, LLVM clang-cl 23.1.7, CMake, Ninja, NASM, vcpkg)
pwsh -File .\scripts\bootstrap-tools.ps1

# 2. Build C++23 TrueHDRCore.dll, WinUI 3 app, run all tests, and publish portable release to dist/
pwsh -File .\scripts\build-all.ps1 -Publish

# 3. Launch WinUI 3 GUI
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe

# Or run headless CLI mode (optional --sdr-suffix / --no-sdr-suffix)
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --cli --input ./photos --overwrite
```

---

## Project Structure

```text
├── native/
│   ├── TrueHDRCore/             – C++23 native codec DLL (libpng, libjpeg-turbo, jpegli, libultrahdr, libavif, libheif, libjxl, OpenEXR, lcms2)
│   ├── triplets/                – Hybrid portable x64-windows-portable & clang-cl-toolchain vcpkg triplets
│   └── vcpkg-overlays/          – Multi-bit-depth x265 (8+10-bit AVX2), libheif (tmap + Main 10), and google/jpegli port overlays
├── src/
│   ├── TrueHDR.Core/            – Headless .NET 10 domain library, PNG metadata inspector, P/Invoke bridge, IPC worker, pipeline & CLI
│   └── TrueHDRPhotoConverter/   – WinUI 3 (WindowsAppSDK 2.7) Fluent Design desktop application
├── tests/TrueHDR.Core.Tests/    – xUnit unit, metadata, cancellation & full native DLL interop test suite
├── scripts/                     – bootstrap-tools.ps1, use-tools-env.ps1, build-all.ps1, capture-web-screenshots.ps1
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
