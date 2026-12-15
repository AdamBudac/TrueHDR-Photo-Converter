# TrueHDR Photo Converter

[English](../README.md) | [Slovenčina](./README-SK.md) | **Čeština**

**Web:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

Výkonná nativní **Windows 11** desktopová (GUI) a CLI automatizační aplikace (**`v5.1.1`**) pro rozpoznání, přejmenování a konverzi SDR (8-bit sRGB / Display P3 / Adobe RGB) a True HDR (16-bit Rec.2020 PQ / HLG) PNG fotografií do moderních formátů: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.

Postavena nativně na **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica pozadí) a vlastní **`C++23` statické kodekové knihovně (`TrueHDRCore.dll` `1.1.1`)** zkompilované hybridním toolchainem **LLVM `clang-cl 23.1.7` + `MSVC 14.44`** přímo z oficiálních C/C++ knihoven (`libpng`, `libjpeg-turbo`, `jpegli`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) s čistým runtime dynamickým SIMD dispatchem (`SSE2`/`SSE4`/`AVX2`/`AVX3_DL`/`ZEN4`/`SPR`/`AVX10_2`) — **bez Pythonu, bez FFmpeg a bez externích CLI nástrojů**.

---

## Hlavní funkce

- **Detekce HDR ze skutečných PNG metadat, normalizace barevného prostoru a nedestruktivní zpracování:**
  - Automaticky rozlišuje SDR a HDR PNG soubory **nejprve ze skutečných PNG barevných metadat** (`cICP` PQ/HLG, vložený ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV` — funguje i pro HDR screenshoty z HDRFrame bez `_HDR` v názvu), při absenci metadat použije fallback podle přípony `_HDR`, zachovává třídění `_BW` a rozpoznává existující vstupní přípony `_SDR` / `_BW_SDR` pro přesné párování.
  - **Automatická normalizace vstupních PNG barev:** 0 % režijní fast-path pro kanonické sRGB a Rec.2020 PQ; nekanonické SDR PNG (Display P3, Adobe RGB, ProPhoto) se normalizují přes 16-bit `lcms2` do sRGB a HLG / Display P3 PQ / BT.709 PQ HDR PNG se analyticky normalizují do Rec.2020 PQ (s informačním záznamem v logu).
  - 100 % nedestruktivní zpracování do podsložky `output/` — originální PNG soubory se nikdy nemění.
- **Kompaktní Windows 11 rozhraní (2×2 dashboard):**
  - Přehledné 2×2 rozložení (**Nastavení** | **Název**, **Kodeky a kvalita** | **SDR/HDR výstup**) a sekce **Zpracování** s jedním dynamickým tlačítkem (modré **Zpracovat obrázky** → červené **Zastavit** s potvrzením Ano/Ne, okamžité ukončení worker procesu `< 50 ms` a smazání nedokončených temp souborů).
  - Duální živý průběh (`[x/y | a/b] Zpracovávám HDR: zdroj.png | výstup.ext`), automatický `FileSystemWatcher` + tlačítko Obnovit, automatické přizpůsobení výšky okna podle obsahu s podporou DPI (`1280×720` minimum, maximalizace pod 1080p), úprava hodnot kolečkem myši při hoveru a boční ikonová lišta ve stylu Wintoys.
  - Okamžité přepínání světlého/tmavého/systémového motivu i jazyků **CZ / SK / EN** bez restartu a oddělená konfigurace `settings_app.ini` + `settings_data.cfg`.
- **Kompletní nativní C++23 sada kodeků (`TrueHDRCore.dll` `1.1.1`, striktní `4:2:0` a adaptivní Gain Mapy):**
  - **Adaptivní ISO 21496-1 Gain Mapy (JPEG, AVIF, HEIC, JXL):** Vždy 3kanálové (`4:2:0` pro JPEG/AVIF/HEIC, XYB se `sRGB` transferem pro JXL). Pro **`Q < 100`** se Gain Mapa zmenší na **1/2 lineárního rozlišení** (`ceil(W/2) × ceil(H/2)` přes 2×2 box průměr ve float32 `log2` prostoru) s plynulou křivkou kvality (`[80..99] → Q−10`, `[75..79] → 70`, `[15..74] → Q−5`, `[10..14] → 10`, `[0..9] → Q`) pro ~3–5× menší Gain Mapy při vizuálně identickém HDR. Při **`Q = 100`** zůstává **plné rozlišení 1:1 + `Q_gm = 100`** (v JXL bezztrátový Modular).
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB `SOF0` Baseline s optimalizovaným Huffmanem a volbou enkodéru (**`libjpeg-turbo 3.2.1`** výchozí pro nejčistší přechody bez bandingu nebo **`jpegli 0.12`** pro ~20–30 % menší soubory u texturovaných scén), plus jednoprůchodový ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) se skutečným peak headroomem fotky, `offset = 1/64`, striktním `4:2:0` základem i Gain Mapou a bez duplicitních APP2 markerů.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Vícevláknový `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 dlaždice, čisté CICP `colr(nclx)` (`1/13/1` full u SDR bez nadbytečného ICC, `9/16/9` u 10-bit PQ) a nativní ISO 21496-1 `tmap` Gain Map přímo v RAM (`4:2:0`, SDR-first i Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Upravený `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8+10-bit AVX2) s **512×512 grid dlaždicemi** (kompatibilní s MT dekódováním), explicitním `colr(nclx)`, čistým GPU HW-dekódovatelným **HEVC `Main` (`profile_idc=1`)** a **`Main 10` (`profile_idc=2`, bez RExt)**, plus nativní ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`SDR-first` i `HDR-first`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Ztrátové VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) přes `libjxl 0.13.0` (kompilované přes `clang-cl` s Highway AVX-512/AVX10.2 dynamickým dispatchem) + nativní ISO 21496-1 **`jhgm` Gain Map box** (`SDR-first` i `HDR-first`).
  - **EXR (pouze HDR, `_HDR.exr`):** Nativní `OpenEXR 3.5.5` lineární 16-bit half-float enkodér (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`), všech 14 kompresí (výchozí `LJ2K`), nezávislý na `HDR/PQ` a `HDR/GainMap`.
- **Přehledné schéma přípon a přejmenování:**
  - SDR barevný: bez přípony (nebo volitelně **`_SDR`**) · SDR černobílý: `_BW` (nebo volitelně **`_BW_SDR`**) — přepínač **Přidat příponu `_SDR`** (`sdr_suffix_enabled=false`, CLI `--sdr-suffix` / `--no-sdr-suffix`)
  - HDR/PQ: `_HDR-PQ` / `_BW_HDR-PQ` · HDR/GainMap (SDR First): `_HDR-GM-SF` / `_BW_HDR-GM-SF` · HDR/GainMap (HDR First): `_HDR-GM-HF` / `_BW_HDR-GM-HF` · HDR EXR/zdroj: `_HDR` / `_BW_HDR`

---

## Rychlý start

Není potřeba globální instalace Visual Studia ani .NET SDK — všechny nástroje se stáhnou lokálně do `.tools/`:

```powershell
# 1. Jednorázové stažení lokálního toolchainu (.NET 10, přenosné MSVC 14.44 + Win11 SDK, LLVM clang-cl 23.1.7, CMake, Ninja, NASM, vcpkg)
pwsh -File .\scripts\bootstrap-tools.ps1

# 2. Build C++23 TrueHDRCore.dll, WinUI 3 aplikace, testy a export přenosné verze do dist/
pwsh -File .\scripts\build-all.ps1 -Publish

# 3. Spuštění WinUI 3 GUI nebo CLI
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --cli --input ./photos --overwrite
```

---

## Dokumentace

- **[Uživatelská příručka (CZ)](./README-USER-CZ.md)** · [English](./README-USER.md) · [Slovenčina](./README-USER-SK.md)
- **[Vývojářská příručka (EN)](./README-DEVELOPER.md)** · **[Specifikace (EN)](./SPEC.md)** · **[Tech Stack (EN)](./TECH-STACK.md)**
- **[Agentický kontext (EN)](./README-AI-AGENT.md)** · **[Implementační plán (SK)](./IMPLEMENTATION_PLAN.md)** · **[Audit (SK)](./AUDIT.md)** · **[Výzkum (SK)](./RESEARCH.md)** · **[Historie změn (SK)](./CHANGELOG.md)**
