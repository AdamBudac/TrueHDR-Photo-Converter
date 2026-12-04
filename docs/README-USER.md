# 📖 User Guide (`README-USER.md`)

**English** | [Slovenčina](./README-USER-SK.md) | [Čeština](./README-USER-CZ.md)

This guide is written for end users of **TrueHDR Photo Converter (`v5.0.0`)**.

---

## 1. About the Application

- Automatically classifies, renames, and converts SDR (8-bit sRGB) and True HDR (16-bit Rec.2020 PQ) **PNG** photos into modern formats: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)**, and **OpenEXR (HDR)**.
- Automatically inspects **real PNG color metadata** (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profile, `cLLI`/`mDCV`) first and falls back to `_HDR` filename suffixes when metadata is absent — so both Lightroom HDR exports and HDRFrame screenshots are recognized as HDR automatically.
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
4. **SDR/HDR output (bottom-right card):**
   - **SDR:** Encodes standard 8-bit sRGB SDR PNG images.
   - **HDR/PQ:** Generates 10-bit/PQ Rec.2020 outputs (`_HDR-PQ.jxl`, `_HDR-PQ.heic`, `_HDR-PQ.avif`).
   - **HDR/GainMap (SDR First):** Generates mobile-compatible ISO 21496-1 SDR-first Gain Map outputs (`_HDR-GM-SF.jpg`, `_HDR-GM-SF.jxl`, `_HDR-GM-SF.heic`, `_HDR-GM-SF.avif`) by pairing SDR + HDR PNGs (or deterministic tone-mapped SDR fallback if no paired SDR PNG exists).
   - **HDR/GainMap (HDR First):** Generates Adobe-style HDR-first PQ + Gain Map outputs (`_HDR-GM-HF.jxl`, `_HDR-GM-HF.heic`, `_HDR-GM-HF.avif`) and can run simultaneously alongside `SDR First`.
   - *Note:* `EXR (HDR only)` exports linear Rec.2020 `_HDR.exr` independently of `HDR/PQ` and `HDR/GainMap`.
5. **Processing (bottom card):**
   - Click **Process images** to begin. While running, the button turns red (**Stop**) and displays live dual progress (`[x/y | a/b] Processing HDR: source.png | current_output.ext`). Clicking **Stop** prompts for confirmation (**Yes / No**), then immediately aborts encoding and removes unfinished temp files.
   - When finished, a summary dialog displays counts, elapsed duration, and buttons for **Open output**, **Open logs**, and **Close**.
6. **Appearance, Language & Updates (left icon sidebar):**
   - Open **Application Settings** (gear icon) to switch **Light / Dark / System** theme and **English / Slovenčina / Čeština** live without restarting (`settings_app.ini` + `settings_data.cfg`).
   - Use **Check for Updates**, **Help**, and **About** from the bottom of the sidebar.

---

## 4. Troubleshooting (FAQ)

- **Windows SmartScreen warning on first launch:** Because the executable is unsigned, click **More info → Run anyway**.
- **Where are my converted files and logs?** Converted files are saved inside `<selected directory>\output\`. Structured run logs (`run_*.log` and `run_*_errors.log`) are stored in `%APPDATA%\TrueHDRPhotoConverter\logs\` (or `data\logs\` in portable mode) and can be opened directly via **Open logs** in the summary dialog.
- **A single codec failed for one photo:** Processing automatically retries once and continues with all remaining codecs and photos; check the error log via **Open logs** for details.
