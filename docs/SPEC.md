# 📐 Product Specification (`SPEC.md`)

Comprehensive specification for **TrueHDR Photo Converter (`v5.1.1`)** — native Windows 11 **`.NET 10` (`C#`) + `WinUI 3` + `C++23` (`TrueHDRCore.dll` `1.1.1`)** desktop GUI and headless CLI application.

---

## 1. Scope & Product Goals

- **Primary Goal:** Provide a fast, self-contained Windows 11 desktop GUI and headless CLI tool to classify, rename, and convert SDR (8-bit sRGB) and True HDR (16-bit Rec.2020 PQ) PNG photographic exports into modern delivery and archival formats (JPEG, Ultra HDR JPEG, JPEG XL, HEIC, AVIF, and OpenEXR) with zero external CLI subprocesses.
- **In Scope:**
  - **Input format:** **PNG only** (`.png`) — SDR 8-bit PNG (sRGB fast-path; Display P3 / Adobe RGB / ProPhoto auto-normalized via 16-bit `lcms2` to canonical sRGB) and HDR 16-bit PNG (Rec.2020 PQ fast-path; BT.2100 HLG, Display P3 PQ, BT.709 PQ analytically normalized to canonical Rec.2020 PQ). Legacy EXR and HDR JPEG input scanning removed.
  - **Encoding targets:**
    - **SDR:** JPEG, HEIC, AVIF in strict **8-bit YUV 4:2:0 sRGB**; JXL in native VarDCT XYB sRGB.
    - **HDR/PQ (`_HDR-PQ`):** HEIC (10-bit YUV 4:2:0 limited-range Rec.2020 PQ / HEVC `Main 10`), AVIF (10-bit YUV 4:2:0 Rec.2020 PQ), and JXL (VarDCT Rec.2020 PQ / `RGB_D65_202_Rel_PeQ`).
    - **HDR/GainMap (`_HDR-GM-SF` & `_HDR-GM-HF` — full 4-codec ISO 21496-1 support):**
      - **SDR First (`_HDR-GM-SF` / `_BW_HDR-GM-SF`):** Ultra HDR JPEG (`_HDR-GM-SF.jpg`), AVIF (`_HDR-GM-SF.avif`), HEIC `tmap` (`_HDR-GM-SF.heic`), and JXL `jhgm` (`_HDR-GM-SF.jxl`). Mobile-compatible 8-bit SDR base + HDR boost gain map.
      - **HDR First (`_HDR-GM-HF` / `_BW_HDR-GM-HF`):** Adobe-style 10-bit/PQ Rec.2020 base + SDR attenuation gain map for AVIF (`_HDR-GM-HF.avif`), HEIC `tmap` (`_HDR-GM-HF.heic`), and JXL `jhgm` (`_HDR-GM-HF.jxl`). Can run independently or simultaneously alongside `SDR First` without filename collisions.
    - **EXR (HDR only, `_HDR.exr`):** Native linear 16-bit half-float Rec.2020 OpenEXR (`chromaticities`, `whiteLuminance = 203.0`) with all 14 official compressions ordered `none` → lossless (`rle`..`piz`) → lossy (`b44`..`lj2k`), defaulting to **`lj2k`** (lossy HTJ2K). Triggered **independently** of `HDR/PQ` and `HDR/GainMap` toggles whenever `EXR (HDR only)` is enabled and HDR PNG inputs exist.
  - **Renaming & Output Suffix rules:**
    - SDR Color: `[Prefix][Number].[ext]` (default) or `[Prefix][Number]_SDR.[ext]` when `sdr_suffix_enabled = true`
    - SDR Black & White: `[Prefix][Number]_BW.[ext]` (default) or `[Prefix][Number]_BW_SDR.[ext]` when `sdr_suffix_enabled = true`
    - HDR Source PNG / EXR: `[Prefix][Number]_HDR.[ext]` / `[Prefix][Number]_BW_HDR.[ext]`
    - HDR/PQ Outputs (JXL, HEIC, AVIF): `[Prefix][Number]_HDR-PQ.[ext]` / `[Prefix][Number]_BW_HDR-PQ.[ext]`
    - HDR/GainMap SDR-first Outputs (JPEG, JXL, HEIC, AVIF): `[Prefix][Number]_HDR-GM-SF.[ext]` / `[Prefix][Number]_BW_HDR-GM-SF.[ext]`
    - HDR/GainMap HDR-first Outputs (JXL, HEIC, AVIF): `[Prefix][Number]_HDR-GM-HF.[ext]` / `[Prefix][Number]_BW_HDR-GM-HF.[ext]`
  - **Fault tolerance & cancellation:** Per-step retry (max 2 attempts), partial temp-file cleanup, failure isolation across codecs, and instant out-of-process Stop cancellation (`< 50 ms`) with Yes/No confirmation.
- **Non-Goals:**
  - Direct RAW development (performed in Lightroom/editor prior to PNG export).
  - Arbitrary video encoding or animated image sequences.

---

## 2. Image Classification (Metadata-First + Filename Fallback)

SDR vs. HDR classification is **metadata-first** via `PngMetadataInspector` (fast header-only PNG chunk scan before `IDAT`, zero pixel decoding), with automatic fallback to `_HDR` filename suffixes when no conclusive color-space metadata exists:

1. **PNG `cICP` chunk (authoritative):** transfer `16` (SMPTE ST 2084 PQ) or `18` (ARIB STD-B67 HLG) → **HDR**; explicit SDR transfer (`1`, `4`, `5`, `6`, `13`) → **SDR**.
2. **Embedded ICC v4.4 `cicp` tag inside `iCCP`:** same transfer rules as PNG `cICP`.
3. **PNG HDR mastering chunks (`cLLI` / `mDCV`):** → **HDR**.
4. **`iCCP` profile name hints:** `PQ` / `2084` / `PeQ` / `HLG` / `BT.2100` / `HDR` → **HDR**; `sRGB` / `Display P3` / `Adobe RGB` / `Rec.709` → **SDR**.
5. **PNG `sRGB` chunk:** → **SDR**.
6. **Fallback when color metadata is absent:** `_HDR` / `-HDR` / ` HDR` suffix in filename stem.

Color vs. Black & White sorting uses case-insensitive `_BW` suffixes (`_BW`, `_BW_SDR`, `_SDR_BW`, `_BW_HDR`, `_HDR_BW`), and existing input `_SDR` / `-SDR` / ` SDR` suffixes are stripped when computing `NormalizedBase` for SDR files so paired `Photo_SDR.png` + `Photo_HDR.png` stay in one photo group and never double-suffix:

| Input Signal / Filename Pattern         | Classification    | Canonical Target (`_SDR` OFF) | Canonical Target (`_SDR` ON) |
| --------------------------------------- | ----------------- | ----------------------------- | ---------------------------- |
| SDR PNG (`photo.png`, `photo_SDR.png`)  | SDR Color         | `Image 1.png` (no suffix)     | `Image 1_SDR.png`            |
| SDR PNG (`photo_BW.png`, `photo_BW_SDR.png`) | SDR Black & White | `Image 1_BW.png`         | `Image 1_BW_SDR.png`         |
| HDR PNG (by metadata or `photo_HDR.png`)| HDR Color         | `Image 1_HDR.png`             | `Image 1_HDR.png`            |
| HDR PNG + `_BW` (`photo_BW_HDR.png`)    | HDR Black & White | `Image 1_BW_HDR.png`          | `Image 1_BW_HDR.png`         |

_Note: Numeric suffixes like `-1` or `-2` are never recognized as Black & White markers. Collision-safe metadata overrides: if a file named `*_HDR.png` explicitly carries SDR metadata, `_HDR` is not stripped from its base name; symmetrically, if a file named `*_SDR.png` explicitly carries HDR metadata, `_SDR` is not stripped from its base name. `PngMetadataInspector.InspectColorInfo` also reports non-canonical input PNG color spaces (Display P3 / Adobe RGB SDR, HLG / Display P3 PQ / BT.709 PQ HDR) so `BatchProcessor` logs automatic normalization._

---

## 3. Codec Encoding Specifications

### 3.1 Chroma Subsampling & Metadata Policy (Mandatory Invariant)

- **Strict `4:2:0`:** Both primary photos AND all 3-channel Gain Maps in **JPEG, AVIF, and HEIC** MUST use **`4:2:0`** chroma subsampling (zero 4:4:4). JPEG XL uses native psychovisual **XYB** (`JXL_TRANSFER_FUNCTION_SRGB` on the naked gain map codestream for uniform quantization across `[0..255]`).
- **ISO 21496-1 Gain Map Math, Sizing & Quality Curve (Unified across JPEG, AVIF, HEIC `tmap`, JXL `jhgm`):**
  - Normative Adobe/ISO offsets: `offset_sdr = offset_hdr = 1/64 = 0.015625` (prevents black-shadow gain explosion to `-14 EV` and improves 8-bit gain map precision by 5–7×).
  - Real image peak headroom: computed directly from the image's full-resolution Rec.2020 linear peak (`max(205.0, peak_nits) / 203.0`), never hardcoded to the `10,000 / 203 = 49.26` container ceiling.
  - **Resolution, Bounds & Quality Rule:** Always 3-channel (`is_multichannel = true`, even for `_BW`) with unified cross-channel `[min_all, max_all]` bounds so zero-gain regions (SDR == HDR, e.g. dark shadows) encode as strictly neutral gray `(v, v, v)` (`Cb=Cr=128` in 4:2:0 YCbCr, `X=0, B−Y=0` in JXL XYB), preventing shadow chroma drift while preserving full 3-channel HDR highlight fidelity.
    - **`Q == 100`:** Keeps **full 1:1 resolution (`W × H`)** and **`Q_gm = 100`** (lossless Modular in JXL).
    - **`Q < 100`:** Computes full-resolution float32 `log2` gain first, downsamples to **1/2 linear resolution (`ceil(W/2) × ceil(H/2)`)** via exact 2×2 Box/Area average in float32 `log2` space (skipping downscale only if `min(W, H) < 128`), then computes `min_ev`/`max_ev` after downsampling and encodes with smooth monotonic quality curve `compute_gain_map_quality(Q)`: `[80..99] → Q−10`, `[75..79] → 70`, `[15..74] → Q−5`, `[10..14] → 10`, `[0..9] → Q`.
- **Input PNG Color-Space Normalization & Metadata Pass-Through:**
  - `png_io.cpp` extracts `cICP`, `sRGB`, `gAMA`, `cHRM`, `iCCP`, `eXIf`, and `iTXt` XMP via `libpng 1.6.59`.
  - **0% overhead fast-path** for canonical sRGB SDR and Rec.2020 PQ HDR PNGs (and untagged PNGs).
  - Non-sRGB SDR PNGs (Display P3, Adobe RGB, ProPhoto, etc.) are converted to canonical sRGB via analytical CICP or 16-bit `lcms2` + BPC (replacing `meta.icc` with `standard_srgb_icc()`).
  - Non-Rec.2020-PQ HDR PNGs (ITU-R BT.2100 HLG `gamma=1.2` @ 1000 nits → 203 nits ref, Display P3 PQ, BT.709 PQ) are normalized analytically in `color_math.hpp` (never via `lcms2` PCS) to canonical 16-bit Rec.2020 PQ.
  - Preserves EXIF/XMP cleanly without injecting conflicting PNG ICC profiles onto CICP streams.

### 3.2 SDR Pipeline (8-bit Input)

- **JPEG:** Selectable encoder — **`libjpeg-turbo 3.2.1`** (default; cleanest smooth gradients / minimal banding) or **`jpegli 0.12`** (custom `google/jpegli` overlay; ~20–30% smaller files on textured scenes, higher banding risk in smooth gradients). Both emit strict 8-bit `4:2:0` sRGB `SOF0` Baseline DCT with `optimize_coding = TRUE` and preserve ICC/EXIF/XMP.
- **AVIF:** `libavif 1.4.2` (`aom 3.15.3`) — `quality=<Q>`, `speed=6`, `4×4` tile grid (`tileRowsLog2=2`, `tileColsLog2=2`), `YUV420`, **pure CICP `colr(nclx) = 1/13/1` full range** (`include_icc = false`, zero redundant `colr(prof)` bloat, 100% consistent with `_HDR-GM-SF.avif`, SDR HEIC, and SDR JXL).
- **HEIC:** `libheif 1.23.7` + `x265 4.3` — `quality=<Q>`, `YUV420`, explicit container `colr(nclx) = 1/13/1`, **512×512 grid tiling** (when width or height > 512), HEVC **`Main` (`profile_idc=1`)**.
- **JXL:** `libjxl 0.13.0` — lossy VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`, multi-threaded).

### 3.3 HDR Pipeline (16-bit Input, Rec.2020 PQ)

- **AVIF PQ (`_HDR-PQ.avif`):** `libavif 1.4.2` (`aom 3.15.3`) — 10-bit `YUV420`, pure CICP `9/16/9` (no conflicting ICC profile), `speed=6`, `4×4` tile grid, multi-threaded.
- **AVIF Gain Map (`_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Native `libavif 1.4.2` in RAM — ISO 21496-1 `tmap`, strict `4:2:0` base + `4:2:0` adaptive gain map (`qualityGainMap = compute_gain_map_quality(Q)`), `4×4` tile grid (clamped `<= 1` if downscaled gain map `< 256 px`), both `-SF` (`sdr_first`) and `-HF` (`hdr_first`).
- **HEIC PQ (`_HDR-PQ.heic`):** `libheif 1.23.7` + 10-bit `x265 4.3` — 10-bit `YUV420`, **limited range (`full_range_flag=0`)**, explicit container `colr(nclx) = 9/16/9` (no conflicting ICC), **512×512 grid tiling**, emitting pure GPU hardware-decodable **HEVC `Main 10` (`profile_idc=2`, never `RExt` `profile_idc=4`)**.
- **HEIC Gain Map (`_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Custom `libheif 1.23.7` `tmap` overlay — ISO/IEC 23008-12 `tmap` derived item + hidden `4:2:0` adaptive gain map (dedicated `x265` encoder at `compute_gain_map_quality(Q)`) + `dimg`/`ispe`/`pixi`/`colr(nclx)` + `altr` entity group + `tmap` brand + 512×512 grid tiling; supports both `-SF` (`Main` 8-bit base) and `-HF` (`Main 10` 10-bit PQ base).
- **JXL PQ (`_HDR-PQ.jxl`):** `libjxl 0.13.0` — VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`, `RGB_D65_202_Rel_PeQ`).
- **JXL Gain Map (`_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** `libjxl 0.13.0` + `JxlEncoderAddBox("jhgm", ...)` — exact ISO 21496-1 `jhgm` box (alternate `ColorEncoding` + ISO metadata + `alt_icc_size = 0` + naked JXL gain map codestream tagged `JXL_TRANSFER_FUNCTION_SRGB` at `compute_gain_map_quality(Q)`, lossless Modular 1:1 at `Q = 100`); supports both `-SF` and `-HF`.
- **Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** Single-pass ISO 21496-1 Gain Map engine + `libultrahdr 2.0.2` (Scenario 4 muxing, pure ISO 21496-1 `APP2` + CIPA DC-007 `MPF` with `UHDR_WRITE_ISO=ON`, `UHDR_WRITE_XMP=OFF`, no legacy `hdrgm:` XMP) — single optimized `4:2:0` Baseline SDR JPEG base + `4:2:0` 3-channel adaptive gain map (`compute_gain_map_quality(Q)`, both encoded via the selected JPEG encoder: `libjpeg-turbo` default or `jpegli`) with Rec.2020 alternate ICC, `offset = 1/64`, real peak headroom, zero double-encode and zero duplicate APP2 markers.
- **EXR (HDR only, `_HDR.exr`):** Native `OpenEXR 3.5.5` — PQ EOTF → linear 16-bit half-float Rec.2020 (`chromaticities`, `whiteLuminance = 203.0`), all 14 compressions, default `lj2k` (lossy HTJ2K). Triggered independently of `HDR/PQ` and `HDR/GainMap`.

---

## 4. User Interface & Settings

- **Settings Persistence:**
  - Stored in `data/` (portable mode) or `%APPDATA%\TrueHDRPhotoConverter\` (standard mode):
    - `settings_app.ini` — Application UI preferences (`Language`: `system`/`en`/`sk`/`cs`, `Theme`: `system`/`light`/`dark`). Auto-created on first launch.
    - `settings_data.cfg` — Converter configuration (renaming, codecs, qualities, `jpeg_encoder` defaulting to `libjpeg-turbo`, `sdr_enabled`, `sdr_suffix_enabled` defaulting to `false`, `hdr_pq_enabled`, `hdr_gm_enabled`, `hdr_gm_hf_enabled`, EXR compression, last input dir), with transparent fallback read for legacy `settings.json`.
- **WinUI 3 Desktop UX:**
  - Minimum window size `1280×720`; screens `< 1080p` (`OuterBounds.Height < 1080`) launch maximized; screens `>= 1080p` launch windowed (`1280` wide) and automatically fit window height to the measured Converter content height on first layout (DPI-aware via `RasterizationScale`).
  - Wintoys-style 3-layer shell (`MicaAlt` backdrop + 48 px icon rail + rounded Layer 1 content surface + Layer 2 cards) and compact **2×2 Converter dashboard** (`Settings` | `Name` with base-only live preview without `_SDR`/`_HDR`/`_BW` suffixes, `Codecs and quality` with `libjpeg-turbo`/`jpegli` selector | `SDR/HDR output` with inline **Add `_SDR` suffix** beside `SDR`) + `Processing` card with a single dynamic action button (blue `Process images` → red `Stop` with equal-button Yes/No confirmation dialog).
  - Dual live progress (`[x/y | a/b] Processing SDR/HDR: source.png | current_output.ext`, 1-based current index in text, completed outputs on progress bar), human-readable pluralized duration (`SummaryDialog` with fixed width & identical native rounded buttons), automatic `FileSystemWatcher` + Refresh button, hover wheel editing without focus, regex-filtered numeric inputs, click-outside unfocus, and native Win32 COM `IFileOpenDialog` (`FOS_PICKFOLDERS`).
  - Sidebar views: `Converter`, `Check for Updates`, `Help`, `About` (aligned 220 px columns for Version, Web `https://adambudac.github.io/truehdr-photo-converter/`, GitHub, and vertical library table), `Application Settings`.
- **Counters & Zerofill:**
  - Default prefix: `Image` (without underscore).
  - `Add space` (`space_after_prefix`, default `True`): automatically inserts a space between prefix and counter unless the prefix already ends with `" "`, `"_"`, or `"-"`.
  - Start counter: 64-bit `0` to `999,999,999,999`.
  - Zerofill digits: `1` to `99` (`Auto` = `len(str(start + group_count - 1))`; `Manual` = `max(auto, manual_digits)`).
- **Logs:**
  - Structured run logs (`run_YYYYMMDD_HHMMSS.log` and `run_YYYYMMDD_HHMMSS_errors.log`) stored in `%APPDATA%\TrueHDRPhotoConverter\logs\` (or `data\logs\` in portable mode).
