# TrueHDR Photo Converter

[English](../README.md) | [Slovenčina](./README-SK.md) | **Čeština**

**Web:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

Výkonná nativní **Windows 11** desktopová (GUI) a CLI automatizační aplikace (**`v5.0.0`**) pro rozpoznání, přejmenování a konverzi SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) PNG fotografií do moderních formátů: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.

Postavena nativně na **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica pozadí) a vlastní **`C++23` statické kodekové knihovně (`TrueHDRCore.dll`)** zkompilované přímo z oficiálních C/C++ knihoven (`libpng`, `libjpeg-turbo`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) — **bez Pythonu, bez FFmpeg a bez externích CLI nástrojů**.

---

## Hlavní funkce

- **Detekce HDR ze skutečných PNG metadat + nedestruktivní zpracování:**
  - Automaticky rozlišuje SDR a HDR PNG soubory **nejprve ze skutečných PNG barevných metadat** (`cICP` PQ/HLG, vložený ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV` — funguje i pro HDR screenshoty z HDRFrame bez `_HDR` v názvu), při absenci metadat použije fallback podle přípony `_HDR` v názvu a zachovává třídění na barevné / černobílé (`_BW`).
  - 100 % nedestruktivní zpracování do podsložky `output/` — originální PNG soubory se nikdy nemění.
- **Kompaktní Windows 11 rozhraní (2×2 dashboard):**
  - Přehledné 2×2 rozložení (**Nastavení** | **Název**, **Kodeky a kvalita** | **SDR/HDR výstup**) a sekce **Zpracování** s jedním dynamickým tlačítkem (modré **Zpracovat obrázky** → červené **Zastavit** s potvrzením Ano/Ne, okamžité ukončení worker procesu `< 50 ms` a smazání nedokončených temp souborů).
  - Duální živý průběh (`[x/y | a/b] Zpracovávám HDR: zdroj.png | výstup.ext`), automatický `FileSystemWatcher` + tlačítko Obnovit, automatické přizpůsobení výšky okna podle obsahu s podporou DPI (`1280×720` minimum, maximalizace pod 1080p), úprava hodnot kolečkem myši při hoveru a boční ikonová lišta ve stylu Wintoys.
  - Okamžité přepínání světlého/tmavého/systémového motivu i jazyků **CZ / SK / EN** bez restartu a oddělená konfigurace `settings_app.ini` + `settings_data.cfg`.
- **Kompletní nativní C++23 sada kodeků (`TrueHDRCore.dll`, striktní `4:2:0`):**
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB (`libjpeg-turbo 3.2.1`) a jednoprůchodový ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) se skutečným peak headroomem fotky, `offset = 1/64`, striktním `4:2:0` základem i Gain Mapou a bez duplicitních APP2 markerů.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Vícevláknový `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 dlaždice, čistý CICP `9/16/9` u PQ a nativní ISO 21496-1 `tmap` Gain Map přímo v RAM (`4:2:0`, SDR-first i Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Upravený `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8+10-bit AVX2) s **512×512 grid dlaždicemi** (kompatibilní s MT dekódováním), explicitním `colr(nclx)`, čistým GPU HW-dekódovatelným **HEVC `Main` (`profile_idc=1`)** a **`Main 10` (`profile_idc=2`, bez RExt)**, plus nativní ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`SDR-first` i `HDR-first`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Ztrátové VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) přes `libjxl 0.13.0` + nativní ISO 21496-1 **`jhgm` Gain Map box** (`SDR-first` i `HDR-first`).
  - **EXR (pouze HDR, `_HDR.exr`):** Nativní `OpenEXR 3.5.5` lineární 16-bit half-float enkodér (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`), všech 14 kompresí (výchozí `LJ2K`), nezávislý na `HDR/PQ` a `HDR/GainMap`.

---

## Rychlý start

Není potřeba globální instalace Visual Studia ani .NET SDK — všechny nástroje se stáhnou lokálně do `.tools/`:

```powershell
# 1. Jednorázové stažení lokálního toolchainu (.NET 10, přenosné MSVC 14.44 + Win11 SDK, CMake, Ninja, NASM, vcpkg)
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
