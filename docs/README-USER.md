# 📖 User Guide (`README-USER.md`)

**English** | [Slovenčina](./README-USER-SK.md) | [Čeština](./README-USER-CZ.md)

This guide is written for end users of **TrueHDR Photo Converter (`v5.1.1`)**.

---

## 1. About the Application

- Automatically classifies, renames, and converts SDR (8-bit sRGB / Display P3 / Adobe RGB) and True HDR (16-bit Rec.2020 PQ / HLG) **PNG** photos into modern formats: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)**, and **OpenEXR (HDR)**.
- Automatically inspects **real PNG color metadata** (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profile, `cLLI`/`mDCV`) first, automatically normalizes non-canonical PNG color spaces (Display P3 / Adobe RGB SDR → sRGB; HLG / Display P3 PQ HDR → Rec.2020 PQ), and falls back to `_HDR` filename suffixes when metadata is absent — recognizing Lightroom exports, HDRFrame screenshots, and input PNGs with or without `_SDR` / `_BW_SDR`.
- Never overwrites original files — all results are written safely into an `output/` subfolder inside your chosen image directory.

---

## 2. Requirements & Launching

- **Operating System:** Windows 11 (recommended) / Windows 10 (64-bit)
- **Other Requirements:** None — the portable release (`dist/TrueHDRPhotoConverter/`) is completely self-contained (`.NET 10` + WinUI 3 + native C++23 `TrueHDRCore.dll`, zero external CLI tools).
- Launch **`TrueHDRPhotoConverter.exe`** directly from the release folder.

---

## 3. Getting Started

1. **Settings (top-left card):**
   - Use **Load settings** / **Save settings** to restore or save converter defaults (`settings_data.cfg`).
   - Click **Select image directory** to pick a folder with SDR and/or HDR PNG photos, or **Open output** to jump directly to `output/`.
   - The folder is watched automatically (`FileSystemWatcher`) whenever PNG files are added, renamed, or deleted; you can also click the **Refresh** button next to the path input.
2. **Name (top-right card):**
   - **Rename:** Enable/disable batch renaming and set your prefix (default `Image`).
   - **Add space:** Automatically inserts a space between prefix and counter (e.g., `Vacation 1`), unless the prefix already ends with space, `_`, or `-`.
   - **Counter & Zerofill:** Starting counter (`0`–`999,999,999,999`) and automatic or manual zero-padding (`1`–`99` digits) with a single-line live preview (`Vacation 1.ext`). Hover over any numeric box or dropdown and scroll the mouse wheel to adjust values without clicking.
3. **Codecs and quality (bottom-left card):**
   - Enable any combination of **JPEG**, **JPEG XL**, **HEIC**, **AVIF** (quality `0`–`100`) and **EXR (HDR only)** (all 14 OpenEXR compressions, default `LJ2K (Lossy HTJ2K)`).
   - Next to **JPEG** quality, pick the JPEG encoder library (**`libjpeg-turbo`** default or **`jpegli`**). Both emit standard 8-bit `4:2:0` sRGB `SOF0` Baseline JPEGs with optimized Huffman tables and apply to both SDR JPEG and Ultra HDR JPEG (SDR base + 4:2:0 Gain Map). The selection is saved in `settings_data.cfg`.
4. **SDR/HDR output (bottom-right card):**
   - **SDR** & **Add `_SDR` suffix:** Encodes standard 8-bit sRGB SDR PNG images. Check **Add `_SDR` suffix** (default off; saved as `sdr_suffix_enabled` in `settings_data.cfg`, CLI `--sdr-suffix` / `--no-sdr-suffix`) to append `_SDR` at the exact same position as `_HDR` (`Image 1_SDR.jpg`, `Image 1_BW_SDR.jpg`). Works whether renaming is enabled or disabled and never duplicates an existing `_SDR` suffix.
   - **HDR/PQ:** Generates 10-bit/PQ Rec.2020 outputs (`_HDR-PQ.jxl`, `_HDR-PQ.heic`, `_HDR-PQ.avif`).
   - **HDR/GainMap (SDR First):** Generates mobile-compatible ISO 21496-1 SDR-first Gain Map outputs (`_HDR-GM-SF.jpg`, `_HDR-GM-SF.jxl`, `_HDR-GM-SF.heic`, `_HDR-GM-SF.avif`) by pairing SDR + HDR PNGs (or deterministic tone-mapped SDR fallback if no paired SDR PNG exists). For `Q < 100`, Gain Maps use compact 1/2 linear resolution with adaptive quality (`Q−10` for `Q 80–99`, `70` for `75–79`, `Q−5` for `15–74`, `10` for `10–14`); at **`Q = 100`**, Gain Maps keep **full 1:1 resolution + `Q = 100`** (lossless Modular in JXL).
   - **HDR/GainMap (HDR First):** Generates Adobe-style HDR-first PQ + Gain Map outputs (`_HDR-GM-HF.jxl`, `_HDR-GM-HF.heic`, `_HDR-GM-HF.avif`) and can run simultaneously alongside `SDR First`.
   - *Note:* `EXR (HDR only)` exports linear Rec.2020 `_HDR.exr` independently of `HDR/PQ` and `HDR/GainMap`.
5. **Processing (bottom card):**
   - Click **Process images** to begin. While running, the button turns red (**Stop**) and displays live dual progress (`[x/y | a/b] Processing HDR: source.png | current_output.ext`). Clicking **Stop** prompts for confirmation (**Yes / No**), then immediately aborts encoding and removes unfinished temp files.
   - When finished, a summary dialog displays counts, elapsed duration, and buttons for **Open output**, **Open logs**, and **Close**.
6. **Appearance, Language & Updates (left icon sidebar):**
   - Open **Application Settings** (gear icon) to switch **Light / Dark / System** theme and **English / Slovenčina / Čeština** live without restarting (`settings_app.ini` + `settings_data.cfg`).
   - Use **Check for Updates**, **Help**, and **About** from the bottom of the sidebar.

---

## 4. Choosing the Right Codec & JPEG Encoder

| Format / Encoder | Best Used For | Trade-offs / Notes |
|---|---|---|
| **JPEG (`libjpeg-turbo`, default)** | Photos with **smooth tonal gradients** — clear skies, glossy car paint, studio backdrops, subtle shadows, architectural walls — where avoiding **banding** is critical. | Safest default across all photo genres. Larger files than `jpegli` at the same quality number, but cleaner micro-gradients and minimal banding. |
| **JPEG (`jpegli`)** | **Richly textured / detailed scenes** (landscapes with foliage, cityscapes, fabrics, street/reportage) when you want **~20–30% smaller files** at similar sharpness and chroma fidelity. | Uses psychovisual adaptive quantization (`zero-bias`), which can introduce **stronger visible banding in smooth gradients** than `libjpeg-turbo`. Always inspect smooth skies/surfaces if using `jpegli`. |
| **JPEG XL (`.jxl`)** | Highest photographic quality-per-byte for both SDR and HDR (`_HDR-PQ` & ISO 21496-1 `jhgm` Gain Map) with virtually zero banding. | Newer format; check target viewer/platform support. |
| **HEIC (`.heic`)** | Compact 8-bit SDR and 10-bit PQ / `tmap` Gain Map HDR with hardware GPU decoding on Windows 11, macOS, and iOS. | Slower encode than JPEG (`x265`). |
| **AVIF (`.avif`)** | Web & cross-platform compact 8-bit SDR and 10-bit PQ / Gain Map HDR (`libavif` + `aom`). | Slowest encode (`aom`); best compression for web publishing. |
| **OpenEXR (`.exr`, HDR only)** | Archival linear 16-bit half-float Rec.2020 master files for grading, VFX, or re-exporting later. | Large files; default `LJ2K` (HTJ2K) offers the best speed/size balance. |

---

## 5. Troubleshooting (FAQ)

- **Windows SmartScreen warning on first launch:** Because the executable is unsigned, click **More info → Run anyway**.
- **Where are my converted files and logs?** Converted files are saved inside `<selected directory>\output\`. Structured run logs (`run_*.log` and `run_*_errors.log`) are stored in `%APPDATA%\TrueHDRPhotoConverter\logs\` (or `data\logs\` in portable mode) and can be opened directly via **Open logs** in the summary dialog.
- **A single codec failed for one photo:** Processing automatically retries once and continues with all remaining codecs and photos; check the error log via **Open logs** for details.
