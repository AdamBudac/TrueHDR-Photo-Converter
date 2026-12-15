# 🗺️ Implementačný plán (`IMPLEMENTATION_PLAN.md`)

Prehľad schválených etáp, aktuálneho stavu a overených výsledkov projektu **TrueHDR Photo Converter**.

---

## Etapa 1 – Stabilizácia kodekov, auditu a living dokumentácie (`2026-11-23`)

Stav: **dokončené a overené**

- [x] Prvotný audit a uzavretie všetkých nálezov (`AUD-001` až `AUD-010`)
- [x] Analýza referenčných súborov z Lightroomu a Photoshopu (SDR sRGB vs. HDR Rec.2020 PQ 10/16-bit, EXR PIZ)
- [x] Oprava HDR HEIC PQ (`transfer_characteristic=16`), odstránenie `--ignore-icc`, oprava SDR AVIF CICP (`1/13/1`), čistá suffixová schéma (`_BW`, `_HDR`, `_BW_HDR`), `pytest.ini`, zerofill 1–99, logy v `logs/`
- [x] Zjednotenie a migrácia living dokumentácie a odstránenie `.old` súborov

## Etapa 2 – HDR/PQ, HDR/GainMap, OpenEXR a GUI ergonómia (`2026-11-23`)

Stav: **dokončené a overené**

- [x] Nová GUI sekcia **SDR/HDR processing** (`SDR`, `HDR/PQ`, `HDR/GainMap`), presné zarovnanie `Settings` ↔ `Codecs`, checkbox `Add space` (`space_after_prefix`) a predvolený prefix `Image`
- [x] Suffixy `_HDR-PQ` a `_HDR-GM`, Rec.2020 PQ Ultra HDR JPEG (párový aj Scenario 0 fallback) a ISO 21496-1 AVIF Gain Map
- [x] Jednorazové spúšťanie `_HDR-PQ.jxl` a `_HDR-PQ.heic` pri zapnutom aspoň jednom HDR režime
- [x] Natívny Python `OpenEXR 3.5.5` enkóder (`EXR (HDR only)`, nezávislý od `HDR/PQ` a `HDR/GainMap`, všetkých 14 kompresií, default `LJ2K`, Rec.2020 `chromaticities`, `whiteLuminance = 203.0`)

## Etapa 3 – Natívne Python enkódery a Windows Release balíky (`2026-11-23`)

Stav: **dokončené a overené**

- [x] Prechod na natívne Python knižnice (`imagecodecs 2026.11.11`, `pillow-heif 1.8.1`, `OpenEXR 3.5.5`, `Pillow 13.0.0`, `numpy 2.5.5`) – 4:2:0 Ultra HDR JPEG Scenár 3, viacvláknový AVIF (`tilelog2=(2, 2)`, `os.cpu_count()`)
- [x] Priečinok `bin/` (`avifgainmaputil.exe` + `cjxl.exe` a DLL) prioritizovaný v `PATH`
- [x] `tools/build_exe.py` generujúci oba release balíky: `dist/TrueHDRPhotoConverter.exe` (`--onefile`) aj prenosný `dist/TrueHDRPhotoConverter/` + `dist/TrueHDRPhotoConverter.zip` (`--onedir`)
- [x] Kompletná synchronizácia dokumentácie (EN/SK/CZ), `AGENTS.md`, `.gitignore` a `.gitattributes`

### Výsledky overenia (Etapa 3)

- `2026-11-23`: `python -m pytest -v` → **48/48 testov prešlo**.
- `2026-11-23`: Overené konverzie 6000×4000 v `temp/conversions/` a `temp/conversions/python/` cez `ffprobe`, `OpenEXR` aj `ultrahdr_app -m 1 -P`, plus vizuálne overenie v galérii.
- `2026-11-23`: Overené samostatné spustenie a kompletná 10-výstupová konverzia z `dist/TrueHDRPhotoConverter.exe` aj prenosného `dist/TrueHDRPhotoConverter/TrueHDRPhotoConverter.exe` v izolovanom `PATH = C:\Windows\System32`.

---

## Etapa 4 – Side-by-Side `python/` + `csharp/` (`.NET 10` / `WinUI 3` / `C++23`), kompletná podpora Gain Map (`tmap`, `jhgm`, Adobe `HDR-first`) a opravy všetkých auditovaných chýb kodekov (`2026-12-03`)

Stav: **dokončené a overené**

- [x] Reštrukturalizácia repozitára na paralelné edície `python/` (existujúca PySide6 verzia) a `csharp/` (nová natívna Windows 11 verzia) + `.tools/` (gitignored lokálny toolchain bez globálnej inštalácie Visual Studia)
- [x] Backport všetkých kritických auditovaných opráv do `python/` (`python_encoders.py`, `converter.py`): jednoprechodový Ultra HDR JPEG (`offset=1/64`, reálny peak headroom, striktné `4:2:0`, bez duplicitných APP2), HEIC `512×512` grid + explicitný `colr(nclx)` + `full_range_flag=0` pri 10-bit PQ, čistý AVIF PQ CICP `9/16/9`, oprava `auto_sdr` `cicp_base=1/13/1`
- [x] Lokálny bootstrap toolchainu v `.tools/` (`csharp/scripts/bootstrap-tools.ps1`, `use-tools-env.ps1`, `build-all.ps1`): `.NET 10 SDK 10.0.404`, prenosný `MSVC 14.44.35207` + `Windows 11 SDK 10.0.26100.0`, `CMake 4.5.1`, `Ninja 1.13.2`, `NASM 2.16.03`, `vcpkg 2026-11-30`, lokálna NuGet cache `.tools/nuget/`
- [x] Natívne `C++23` jadro `TrueHDRCore.dll` (bez FFmpeg a bez externých CLI nástrojov): `libpng 1.6.59`, `libjpeg-turbo 3.2.1`, `libultrahdr 2.0.2`, `libavif 1.4.2` (`aom 3.15.3`, `dav1d 1.5.5`), vlastný `x265 4.3` 8+10-bit AVX2 overlay, vlastný `libheif 1.23.7` overlay (HEVC `Main` `profile_idc=1` & `Main 10` `profile_idc=2` bez RExt + ISO/IEC 23008-12 `tmap`/`altr` Gain Map), `libjxl 0.13.0` (`jhgm` Gain Map box), `OpenEXR 3.5.5` (`openjph`, `imath`), `lcms2 2.19.1`
- [x] Striktné `4:2:0` subsampling pre základné fotky aj všetky 3-kanálové Gain Mapy (JPEG, AVIF, HEIC) a podpora prepínača smeru Gain Mapy (`SDR-first` predvolený + voliteľný Adobe `HDR-first` pre AVIF, HEIC `tmap` a JXL `jhgm`)
- [x] Natívna Windows 11 desktop/CLI aplikácia `.NET 10` + `WinUI 3` (`Microsoft.WindowsAppSDK 2.7.0`, Mica backdrop, `[LibraryImport]` C ABI interop, `TrueHDR.Core`, `TrueHDR.Core.Tests`) a publikácia prenosného balíka do `csharp/dist/TrueHDRPhotoConverter/`
- [x] Kompletná aktualizácia living dokumentácie (EN/SK/CZ) a `AGENTS.md`

### Výsledky overenia (Etapa 4)

- `2026-12-03`: `cd python; python -m pytest -v` → **50/50 testov prešlo**.
- `2026-12-03`: `truehdr_core_test.exe` → **100 % PASS** (`SDR HEIC grid=1 nclx=1 profile_idc=1`, `HDR PQ HEIC grid=1 nclx=1 prof=0 profile_idc=2`, `HDR PQ AVIF nclx=1 prof=0`, `Ultra HDR JPEG ISO_APP2_total=2`, `AVIF GM SDR-first/HDR-first`, `HEIC tmap SDR-first/HDR-first tmap=2 altr=1 grid=2`, `JXL jhgm SDR-first/HDR-first jhgm=1`, `OpenEXR lj2k` + `PIZ`).
- `2026-12-03`: Nezávislá krížová verifikácia výstupov z `TrueHDRCore.dll` cez `avifgainmaputil printmetadata`, `pillow-heif` (0 farebnej odchýlky na čistej červenej, bez BT.601 oranžového posunu), `imagecodecs.ultrahdr_decode_jpeg` (`cap_max=3.113`, `off_sdr=0.015625`, `app2_base=1`, `app2_gm=1`) a `imagecodecs.jpegxl_decode`.
- `2026-12-03`: `pwsh -File .\csharp\scripts\build-all.ps1 -Publish` → **0 Warnings, 0 Errors**, `xUnit` **17/17 PASSED** (vrátane 15-výstupového behu SDR + `_HDR-PQ` + `_HDR-GM-SF` + `_HDR-GM-HF` + `_HDR.exr`), overené spustenie `TrueHDRPhotoConverter.exe --cli --gm-direction both`, overený limit veľkosti okna `1280×720`, automatický zápis `settings_app.ini` a funkčnosť natívneho Win32 COM `IFileOpenDialog` (`FOS_PICKFOLDERS`).
- `2026-12-03`: Overenie 24 MPx `Audi A7 82` v `temp/old/`: `TrueHDRCore.dll` generuje presne 96 (12×8) 512×512 MT grid dlaždíc ako `*_MT.heic` (SDR 8,38 MB / 527,8 ms, HDR-PQ 5,71 MB / 622,9 ms), navyše s `colr(nclx)` a GPU HW-dekódovateľnými profilmi `Main` (`idc=1`) a `Main 10` (`idc=2`).

---

## Etapa 5 – Verzia `5.0.0`: Jednotná natívna Windows 11 architektúra v roote, detekcia PNG HDR metadát, 2×2 dashboard a odstránenie Python edície (`2026-12-04`)

Stav: **dokončené a overené**

- [x] Odstránenie zastaranej Python (`PySide6`) edície po overení, že v čistom Pythone ani cez CLI (`pillow-heif`, `imagecodecs`, `heif-enc`, `cjxl`) nemožno natívne zapisovať HEIC `tmap` ani JXL `jhgm` Gain Mapy
- [x] Presun celého natívneho `.NET 10` + `WinUI 3` + `C++23` projektu z `csharp/` priamo do root priečinka (`native/`, `src/`, `tests/`, `scripts/`, `dist/`, `TrueHDRPhotoConverter.slnx`) a zvýšenie verzie na **`5.0.0`**
- [x] Vyčistenie Python/PySide6/FFmpeg položiek z MCP konfigurácií (`.vscode/mcp.json`, `.agents/plugins/project-mcp/mcp_config.json`), pravidiel (`.agents/rules/`, `.github/instructions/`), `.gitignore`, `AGENTS.md` a celej dokumentácie (EN/SK/CZ)
- [x] Hlavičková detekcia PNG HDR metadát (`PngMetadataInspector`: `cICP` PQ/HLG, ICC `cicp`, `cLLI`/`mDCV`, `iCCP`, `sRGB`) s fallbackom na `_HDR` v názve pri zachovaní triedenia Color / B&W (`_BW`)
- [x] UX vylepšenia `v5.0.0`: kompaktný 2×2 dashboard (`Nastavenia | Názov`, `Kodeky a kvalita | SDR/HDR výstup`), jedno dynamické tlačidlo v `Spracovanie` (modré `Spracovať obrázky` → červené `Zastaviť` s Áno/Nie potvrdením), oprava UTF-8 BOM v IPC workeri (0 falošných 2. pokusov), duálny lokalizovaný priebeh `[x/y | a/b] Spracovávam ...: zdroj.png | výstup.ext`, počítadlo do `999 999 999 999`, automatická DPI-aware výška okna (maximalizácia pod 1080p), `SummaryDialog` s uzamknutou šírkou a zaoblenými tlačidlami, čistý title bar bez ikonky a zarovnaná sekcia About s odkazom `Web` (`https://adambudac.github.io/truehdr-photo-converter/`) + `GitHub`

---

## Etapa 6 – Verzia `5.1.0` (`TrueHDRCore 1.1.0`): Voliteľný `jpegli`, adaptívne 1/2 Gain Mapy, normalizácia vstupných PNG, prípona `_SDR`, hybridný `clang-cl 23.1.7` + `MSVC 14.44` a web (`2026-12-14` – `2026-12-15`)

Stav: **dokončené a overené**

- [x] Vlastný `vcpkg` overlay pre samostatný `google/jpegli` (`0.12`) popri `libjpeg-turbo 3.2.1` (nulová kolízia symbolov, `SOF0` 8-bit `4:2:0` Baseline + optimalizovaný Huffman), voľba enkodéra v GUI, CLI (`--jpeg-encoder`) aj `settings_data.cfg` (predvolený `libjpeg-turbo`)
- [x] Adaptívne 3-kanálové ISO 21496-1 Gain Mapy naprieč JPEG, AVIF, HEIC (`tmap`) aj JXL (`jhgm`): pri `Q < 100` (a `min(W, H) >= 128`) lineárne zmenšenie na `1/2` cez float32 `log2` 2×2 box priemerovanie + monotónna krivka `compute_gain_map_quality(Q)`; pri `Q = 100` plné `1:1` rozlíšenie a `Q_gm = 100` (bezstratový Modular v JXL); JXL Gain Map označená ako `JXL_TRANSFER_FUNCTION_SRGB`
- [x] Automatická normalizácia vstupného farebného priestoru PNG (`png_io.cpp` + `color_math.hpp` + logovanie v `BatchProcessor`): 0 % režijný fast-path na sRGB / Rec.2020 PQ; `Display P3` / `Adobe RGB` / `ProPhoto` SDR → sRGB cez 16-bit `lcms2`; `BT.2100 HLG` / `Display P3 PQ` / `BT.709 PQ` HDR → analyticky do 16-bit `Rec.2020 PQ`
- [x] Čistý SDR AVIF `colr(nclx) = 1/13/1` full range bez redundantného `colr(prof)` ICC profilu
- [x] Voliteľná prípona `_SDR` (`SdrSuffixEnabled`, predvolene `false`): inline checkbox vedľa `SDR`, `settings_data.cfg`, CLI `--sdr-suffix`/`--no-sdr-suffix`, rozpoznávanie `_SDR`/`_BW_SDR` vstupov a čistý základný náhľad názvu bez `_SDR`/`_HDR`
- [x] Hybridný lokálny toolchain `.tools/llvm/` (`LLVM/clang-cl 23.1.7` + `lld-link`) + `.tools/msvc/` (`MSVC 14.44`) s overeným čisto dynamickým runtime SIMD dispatchom (`SSE2/SSE4/AVX2/AVX3_DL/AVX3_ZEN4/AVX3_SPR/AVX10_2`, `0` statických AVX-512/AVX10 príznakov)
- [x] Ultra HDR JPEG muxovanie ponechané na referenčnom `libultrahdr 2.0.2` (Možnosť 0 — čistý ISO 21496-1 `APP2` + `MPF`, bez legacy `hdrgm:` XMP)
- [x] Zvýšenie verzie na **`5.1.0`**, synchronizácia kompletnej dokumentácie (EN/SK/CZ), aktualizácia webstránky `web/` vrátane screenshotov a publikácia `dist/TrueHDRPhotoConverter-v5.1.0-win-x64.zip`

### Výsledky overenia (Etapa 6)

- `2026-12-14` / `2026-12-15`: `pwsh -File .\scripts\build-all.ps1 -Publish` → **Exit 0**, `TrueHDRCore.dll` `1.1.0` (`30,33 MB`, `clang-cl 23.1.7`), `truehdr_core_test.exe` **ALL C++23 TRUEHDRCORE CODEC CHECKS PASSED**, `.NET 10` WinUI 3 **0 Warnings / 0 Errors**, `xUnit` **32/32 PASSED**, ZIP `dist/TrueHDRPhotoConverter-v5.1.0-win-x64.zip` (`40,87 MB`).
- `2026-12-14`: 24 Mpx (`6000×4000`, `Q=99`, `libjpeg-turbo`) CLI benchmark: Ultra HDR JPEG `14,66 MB → 6,19 MB` (Gain Mapa `8,85 MB → 0,38 MB`, **23,3× menšia**), HEIC Gain Map `11,35 MB → 9,24 MB`, SDR AVIF `nclx=1, prof=0`.
- `2026-12-15` (**`v5.1.1` / `TrueHDRCore 1.1.1`**): Opravený stred chrominancie `128.0` v `rgb8_to_yuv420_bt709_full` (`SDR.heic` `d(B−G)` z `−1,26 → +0,22`) a zjednotené hranice `[min_all, max_all]` pre 3-kanálové Gain Mapy (neutrálna sivá v nulovom pozadí: `HDR-GM-SF.jxl` `d(B−G) = +0,23 → 0,00`, `0/720` blokov; `HDR-GM-*.heic` o ~500 KB menšie), overené na `Q=95` v `temp/output/`, `32/32 xUnit PASS`, ZIP `TrueHDRPhotoConverter-v5.1.1-win-x64.zip` (`40,87 MB`).
