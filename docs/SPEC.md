# 📐 Product Specification (`SPEC.md`)

Comprehensive specification for **TrueHDR Photo Converter (`v5.0.0`)** — native Windows 11 **`.NET 10` (`C#`) + `WinUI 3` + `C++23` (`TrueHDRCore.dll`)** desktop GUI and headless CLI application.

---

## 1. Scope & Product Goals

- **Primary Goal:** Provide a fast, self-contained Windows 11 desktop GUI and headless CLI tool to classify, rename, and convert SDR (8-bit sRGB) and True HDR (16-bit Rec.2020 PQ) PNG photographic exports into modern delivery and archival formats (JPEG, Ultra HDR JPEG, JPEG XL, HEIC, AVIF, and OpenEXR) with zero external CLI subprocesses.
- **In Scope:**
  - **Input format:** **PNG only** (`.png`) — SDR 8-bit sRGB PNG and HDR 16-bit Rec.2020 PQ/HLG PNG (legacy EXR and HDR JPEG input scanning removed).
  - **Encoding targets:**
    - **SDR:** JPEG, HEIC, AVIF in strict **8-bit YUV 4:2:0 sRGB**; JXL in native VarDCT XYB sRGB.
    - **HDR/PQ (`_HDR-PQ`):** HEIC (10-bit YUV 4:2:0 limited-range Rec.2020 PQ / HEVC `Main 10`), AVIF (10-bit YUV 4:2:0 Rec.2020 PQ), and JXL (VarDCT Rec.2020 PQ / `RGB_D65_202_Rel_PeQ`).
    - **HDR/GainMap (`_HDR-GM-SF` & `_HDR-GM-HF` — full 4-codec ISO 21496-1 support):**
      - **SDR First (`_HDR-GM-SF` / `_BW_HDR-GM-SF`):** Ultra HDR JPEG (`_HDR-GM-SF.jpg`), AVIF (`_HDR-GM-SF.avif`), HEIC `tmap` (`_HDR-GM-SF.heic`), and JXL `jhgm` (`_HDR-GM-SF.jxl`). Mobile-compatible 8-bit SDR base + HDR boost gain map.
      - **HDR First (`_HDR-GM-HF` / `_BW_HDR-GM-HF`):** Adobe-style 10-bit/PQ Rec.2020 base + SDR attenuation gain map for AVIF (`_HDR-GM-HF.avif`), HEIC `tmap` (`_HDR-GM-HF.heic`), and JXL `jhgm` (`_HDR-GM-HF.jxl`). Can run independently or simultaneously alongside `SDR First` without filename collisions.
    - **EXR (HDR only, `_HDR.exr`):** Native linear 16-bit half-float Rec.2020 OpenEXR (`chromaticities`, `whiteLuminance = 203.0`) with all 14 official compressions ordered `none` → lossless (`rle`..`piz`) → lossy (`b44`..`lj2k`), defaulting to **`lj2k`** (lossy HTJ2K). Triggered **independently** of `HDR/PQ` and `HDR/GainMap` toggles whenever `EXR (HDR only)` is enabled and HDR PNG inputs exist.
  - **Renaming & Output Suffix rules:**
    - SDR Color: `[Prefix][Number].[ext]`
    - SDR Black & White: `[Prefix][Number]_BW.[ext]`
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

Color vs. Black & White sorting uses case-insensitive `_BW` suffixes (`_BW`, `_BW_HDR`, `_HDR_BW`):

| Input Signal / Filename Pattern         | Classification    | Canonical Target Suffix    |
| --------------------------------------- | ----------------- | -------------------------- |
| SDR PNG (`photo.png`)                   | SDR Color         | `Image 1.png` (no suffix)  |
| SDR PNG (`photo_BW.png`)                | SDR Black & White | `Image 1_BW.png`           |
| HDR PNG (by metadata or `photo_HDR.png`)| HDR Color         | `Image 1_HDR.png`          |
| HDR PNG + `_BW` (`photo_BW_HDR.png`)    | HDR Black & White | `Image 1_BW_HDR.png`       |

_Note: Numeric suffixes like `-1` or `-2` are never recognized as Black & White markers. If a file named `*_HDR.png` explicitly carries SDR metadata, `_HDR` is not stripped from its base name so it never collides with a companion SDR PNG._

---

## 3. Codec Encoding Specifications

### 3.1 Chroma Subsampling & Metadata Policy (Mandatory Invariant)

- **Strict `4:2:0`:** Both primary photos AND all 3-channel Gain Maps in **JPEG, AVIF, and HEIC** MUST use **`4:2:0`** chroma subsampling (zero 4:4:4). JPEG XL uses native psychovisual **XYB**.
- **ISO 21496-1 Gain Map Math (Unified across JPEG, AVIF, HEIC `tmap`, JXL `jhgm`):**
  - Normative Adobe/ISO offsets: `offset_sdr = offset_hdr = 1/64 = 0.015625` (prevents black-shadow gain explosion to `-14 EV` and improves 8-bit gain map precision by 5–7×).
  - Real image peak headroom: computed directly from the image's actual Rec.2020 linear peak (`max(205.0, peak_nits) / 203.0`), never hardcoded to the `10,000 / 203 = 49.26` container ceiling.
- **Metadata pass-through:** `TrueHDRCore.dll` extracts `iCCP`, `eXIf`, and `iTXt` XMP chunks once from PNG via `libpng 1.6.59` and preserves EXIF/XMP cleanly without injecting conflicting PNG ICC profiles onto CICP `9/16/9` PQ streams.

### 3.2 SDR Pipeline (8-bit Input)

- **JPEG:** `libjpeg-turbo 3.2.1` — `quality=<Q>`, `4:2:0`, Huffman optimized, preserves ICC/EXIF/XMP.
- **AVIF:** `libavif 1.4.2` (`aom 3.15.3`) — `quality=<Q>`, `speed=6`, `4×4` tile grid (`tileRowsLog2=2`, `tileColsLog2=2`), `YUV420`, CICP `1/13/1` (BT.709 / sRGB / BT.709).
- **HEIC:** `libheif 1.23.7` + `x265 4.3` — `quality=<Q>`, `YUV420`, explicit container `colr(nclx) = 1/13/1`, **512×512 grid tiling** (when width or height > 512), HEVC **`Main` (`profile_idc=1`)**.
- **JXL:** `libjxl 0.13.0` — lossy VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`, multi-threaded).

### 3.3 HDR Pipeline (16-bit Input, Rec.2020 PQ)

- **AVIF PQ (`_HDR-PQ.avif`):** `libavif 1.4.2` (`aom 3.15.3`) — 10-bit `YUV420`, pure CICP `9/16/9` (no conflicting ICC profile), `speed=6`, `4×4` tile grid, multi-threaded.
- **AVIF Gain Map (`_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Native `libavif 1.4.2` in RAM — ISO 21496-1 `tmap`, strict `4:2:0` base + `4:2:0` gain map, `4×4` tile grid, both `-SF` (`sdr_first`) and `-HF` (`hdr_first`).
- **HEIC PQ (`_HDR-PQ.heic`):** `libheif 1.23.7` + 10-bit `x265 4.3` — 10-bit `YUV420`, **limited range (`full_range_flag=0`)**, explicit container `colr(nclx) = 9/16/9` (no conflicting ICC), **512×512 grid tiling**, emitting pure GPU hardware-decodable **HEVC `Main 10` (`profile_idc=2`, never `RExt` `profile_idc=4`)**.
- **HEIC Gain Map (`_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Custom `libheif 1.23.7` `tmap` overlay — ISO/IEC 23008-12 `tmap` derived item + hidden `4:2:0` gain map + `dimg`/`ispe`/`pixi`/`colr(nclx)` + `altr` entity group + `tmap` brand + 512×512 grid tiling; supports both `-SF` (`Main` 8-bit base) and `-HF` (`Main 10` 10-bit PQ base).
- **JXL PQ (`_HDR-PQ.jxl`):** `libjxl 0.13.0` — VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`, `RGB_D65_202_Rel_PeQ`).
- **JXL Gain Map (`_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** `libjxl 0.13.0` + `JxlEncoderAddBox("jhgm", ...)` — exact ISO 21496-1 `jhgm` box (alternate `ColorEncoding` + ISO metadata + naked JXL gain map codestream); supports both `-SF` and `-HF`.
- **Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** Single-pass ISO 21496-1 Gain Map engine + `libultrahdr 2.0.2` — single optimized `4:2:0` SDR JPEG base + `4:2:0` gain map with Rec.2020 alternate ICC, `offset = 1/64`, real peak headroom, zero double-encode and zero duplicate APP2 markers.
- **EXR (HDR only, `_HDR.exr`):** Native `OpenEXR 3.5.5` — PQ EOTF → linear 16-bit half-float Rec.2020 (`chromaticities`, `whiteLuminance = 203.0`), all 14 compressions, default `lj2k` (lossy HTJ2K). Triggered independently of `HDR/PQ` and `HDR/GainMap`.

---

## 4. User Interface & Settings

- **Settings Persistence:**
  - Stored in `data/` (portable mode) or `%APPDATA%\TrueHDRPhotoConverter\` (standard mode):
    - `settings_app.ini` — Application UI preferences (`Language`: `system`/`en`/`sk`/`cs`, `Theme`: `system`/`light`/`dark`). Auto-created on first launch.
    - `settings_data.cfg` — Converter configuration (renaming, codecs, qualities, `sdr_enabled`, `hdr_pq_enabled`, `hdr_gm_enabled`, `hdr_gm_hf_enabled`, EXR compression, last input dir), with transparent fallback read for legacy `settings.json`.
- **WinUI 3 Desktop UX:**
  - Minimum window size `1280×720`; screens `< 1080p` (`OuterBounds.Height < 1080`) launch maximized; screens `>= 1080p` launch windowed (`1280` wide) and automatically fit window height to the measured Converter content height on first layout (DPI-aware via `RasterizationScale`).
  - Wintoys-style 3-layer shell (`MicaAlt` backdrop + 48 px icon rail + rounded Layer 1 content surface + Layer 2 cards) and compact **2×2 Converter dashboard** (`Settings` | `Name`, `Codecs and quality` | `SDR/HDR output`) + `Processing` card with a single dynamic action button (blue `Process images` → red `Stop` with equal-button Yes/No confirmation dialog).
  - Dual live progress (`[x/y | a/b] Processing SDR/HDR: source.png | current_output.ext`, 1-based current index in text, completed outputs on progress bar), human-readable pluralized duration (`SummaryDialog` with fixed width & identical native rounded buttons), automatic `FileSystemWatcher` + Refresh button, hover wheel editing without focus, regex-filtered numeric inputs, click-outside unfocus, and native Win32 COM `IFileOpenDialog` (`FOS_PICKFOLDERS`).
  - Sidebar views: `Converter`, `Check for Updates`, `Help`, `About` (aligned 220 px columns for Version, Web `https://adambudac.github.io/truehdr-photo-converter/`, GitHub, and vertical library table), `Application Settings`.
- **Counters & Zerofill:**
  - Default prefix: `Image` (without underscore).
  - `Add space` (`space_after_prefix`, default `True`): automatically inserts a space between prefix and counter unless the prefix already ends with `" "`, `"_"`, or `"-"`.
  - Start counter: 64-bit `0` to `999,999,999,999`.
  - Zerofill digits: `1` to `99` (`Auto` = `len(str(start + group_count - 1))`; `Manual` = `max(auto, manual_digits)`).
- **Logs:**
  - Structured run logs (`run_YYYYMMDD_HHMMSS.log` and `run_YYYYMMDD_HHMMSS_errors.log`) stored in `%APPDATA%\TrueHDRPhotoConverter\logs\` (or `data\logs\` in portable mode).
