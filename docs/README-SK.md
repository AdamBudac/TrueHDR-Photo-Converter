# TrueHDR Photo Converter

[English](../README.md) | **Slovenčina** | [Čeština](./README-CZ.md)

**Web:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

Výkonná natívna **Windows 11** desktopová (GUI) a CLI automatizačná aplikácia (**`v5.0.0`**) na rozpoznanie, premenovanie a konverziu SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) PNG fotografií do moderných formátov: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.

Postavená natívne na **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica pozadie) a vlastnej **`C++23` statickej kodekovej knižnici (`TrueHDRCore.dll`)** skompilovanej priamo z oficiálnych C/C++ knižníc (`libpng`, `libjpeg-turbo`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) — **bez Pythonu, bez FFmpeg a bez externých CLI nástrojov**.

---

## Hlavné funkcie

- **Detekcia HDR zo skutočných PNG metadát + nedeštruktívne spracovanie:**
  - Automaticky rozlišuje SDR a HDR PNG súbory **najskôr zo skutočných PNG farebných metadát** (`cICP` PQ/HLG, vnorený ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV` — funguje aj pre HDR screenshoty z HDRFrame bez `_HDR` v názve), pri absencii metadát použije fallback podľa prípony `_HDR` v názve a zachováva triedenie na farebné / čiernobiele (`_BW`).
  - 100 % nedeštruktívne spracovanie do podpriečinka `output/` — originálne PNG súbory sa nikdy nemenia.
- **Kompaktné Windows 11 rozhranie (2×2 dashboard):**
  - Prehľadné 2×2 rozloženie (**Nastavenia** | **Názov**, **Kodeky a kvalita** | **SDR/HDR výstup**) a sekcia **Spracovanie** s jedným dynamickým tlačidlom (modré **Spracovať obrázky** → červené **Zastaviť** s potvrdením Áno/Nie, okamžité prerušenie worker procesu `< 50 ms` a zmazanie nedokončených temp súborov).
  - Duálny živý priebeh (`[x/y | a/b] Spracovávam HDR: zdroj.png | výstup.ext`), automatický `FileSystemWatcher` + tlačidlo Obnoviť, automatické prispôsobenie výšky okna podľa obsahu s podporou DPI (`1280×720` minimum, maximalizácia pod 1080p), úprava hodnôt kolieskom myši pri hoveri a bočná ikonová lišta v štýle Wintoys.
  - Okamžité prepínanie svetlej/tmavej/systémovej témy aj jazykov **SK / CZ / EN** bez reštartu a oddelená konfigurácia `settings_app.ini` + `settings_data.cfg`.
- **Kompletná natívna C++23 sada kodekov (`TrueHDRCore.dll`, striktné `4:2:0`):**
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB (`libjpeg-turbo 3.2.1`) a jednoprechodový ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) so skutočným peak headroomom fotky, normovým `offset = 1/64`, striktným `4:2:0` základom aj Gain Mapou a bez duplicitných APP2 markerov.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Viacvláknový `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 dlaždice, čistý CICP `9/16/9` pri PQ a natívny ISO 21496-1 `tmap` Gain Map priamo v RAM (`4:2:0`, SDR-first aj Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Upravený `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8+10-bit AVX2) s **512×512 grid dlaždicami** (kompatibilné s MT dekódovaním), explicitným `colr(nclx)` (`1/13/1` SDR, `9/16/9` limited-range PQ), čistým GPU HW-dekódovateľným **HEVC `Main` (`profile_idc=1`)** a **`Main 10` (`profile_idc=2`, bez RExt)**, plus natívny ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`SDR-first` aj `HDR-first`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Stratové VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) cez `libjxl 0.13.0` (`RGB_D65_202_Rel_PeQ`) + natívny ISO 21496-1 **`jhgm` Gain Map box** (`SDR-first` aj `HDR-first`).
  - **EXR (len HDR, `_HDR.exr`):** Natívny `OpenEXR 3.5.5` lineárny 16-bit half-float enkóder (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`), všetkých 14 kompresií (predvolená `LJ2K`), nezávislý od `HDR/PQ` a `HDR/GainMap`.
- **Prehľadná schéma prípon a premenovania:**
  - SDR farebný: bez prípony · SDR čiernobiely: `_BW`
  - HDR/PQ: `_HDR-PQ` / `_BW_HDR-PQ` · HDR/GainMap (SDR First): `_HDR-GM-SF` / `_BW_HDR-GM-SF` · HDR/GainMap (HDR First): `_HDR-GM-HF` / `_BW_HDR-GM-HF` · HDR EXR/zdroj: `_HDR` / `_BW_HDR`
  - Prefix, automatická medzera (`Pridať medzeru`), 64-bit počítadlo (`0`–`999 999 999 999`), auto/manuálne doplnenie núl (`1`–`99` číslic) a jednoriadkový náhľad.

---

## Rýchly štart

Nie je potrebná globálna inštalácia Visual Studia ani .NET SDK — všetky vývojárske nástroje sa stiahnu lokálne do `.tools/`:

```powershell
# 1. Jednorazové stiahnutie lokálneho toolchainu (.NET 10, prenosné MSVC 14.44 + Win11 SDK, CMake, Ninja, NASM, vcpkg)
pwsh -File .\scripts\bootstrap-tools.ps1

# 2. Build C++23 TrueHDRCore.dll, WinUI 3 aplikácie, testy a export prenosnej verzie do dist/
pwsh -File .\scripts\build-all.ps1 -Publish

# 3. Spustenie WinUI 3 GUI alebo CLI
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe
.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --cli --input ./photos --overwrite
```

---

## Dokumentácia

- **[Používateľská príručka (SK)](./README-USER-SK.md)** · [English](./README-USER.md) · [Čeština](./README-USER-CZ.md)
- **[Vývojárska príručka (EN)](./README-DEVELOPER.md)** · **[Špecifikácia (EN)](./SPEC.md)** · **[Tech Stack (EN)](./TECH-STACK.md)**
- **[Agentický kontext (EN)](./README-AI-AGENT.md)** · **[Implementačný plán (SK)](./IMPLEMENTATION_PLAN.md)** · **[Audit (SK)](./AUDIT.md)** · **[Výskum (SK)](./RESEARCH.md)** · **[Changelog (SK)](./CHANGELOG.md)**
