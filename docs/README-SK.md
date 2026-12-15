# TrueHDR Photo Converter

[English](../README.md) | **Slovenčina** | [Čeština](./README-CZ.md)

**Web:** [adambudac.github.io/TrueHDR-Photo-Converter](https://adambudac.github.io/TrueHDR-Photo-Converter/)

Výkonná natívna **Windows 11** desktopová (GUI) a CLI automatizačná aplikácia (**`v5.1.0`**) na rozpoznanie, premenovanie a konverziu SDR (8-bit sRGB / Display P3 / Adobe RGB) a True HDR (16-bit Rec.2020 PQ / HLG) PNG fotografií do moderných formátov: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.

Postavená natívne na **`.NET 10` (`C#`) + WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Windows 11 Fluent Design / Mica pozadie) a vlastnej **`C++23` statickej kodekovej knižnici (`TrueHDRCore.dll` `1.1.0`)** skompilovanej hybridným toolchainom **LLVM `clang-cl 23.1.7` + `MSVC 14.44`** priamo z oficiálnych C/C++ knižníc (`libpng`, `libjpeg-turbo`, `jpegli`, `libultrahdr`, `libavif`, `libheif`, `x265` 8+10-bit AVX2, `libjxl`, `OpenEXR`, `lcms2`) s čistým runtime dynamickým SIMD dispatchom (`SSE2`/`SSE4`/`AVX2`/`AVX3_DL`/`ZEN4`/`SPR`/`AVX10_2`) — **bez Pythonu, bez FFmpeg a bez externých CLI nástrojov**.

---

## Hlavné funkcie

- **Detekcia HDR zo skutočných PNG metadát, normalizácia farebného priestoru a nedeštruktívne spracovanie:**
  - Automaticky rozlišuje SDR a HDR PNG súbory **najskôr zo skutočných PNG farebných metadát** (`cICP` PQ/HLG, vnorený ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV` — funguje aj pre HDR screenshoty z HDRFrame bez `_HDR` v názve), pri absencii metadát použije fallback podľa prípony `_HDR`, zachováva triedenie `_BW` a rozpoznáva existujúce vstupné prípony `_SDR` / `_BW_SDR` na presné párovanie.
  - **Automatická normalizácia vstupných PNG farieb:** 0 % režijný fast-path pre kanonické sRGB a Rec.2020 PQ; nekanonické SDR PNG (Display P3, Adobe RGB, ProPhoto) sa normalizujú cez 16-bit `lcms2` do sRGB a HLG / Display P3 PQ / BT.709 PQ HDR PNG sa analyticky normalizujú do Rec.2020 PQ (s informačným zápisom v logu).
  - 100 % nedeštruktívne spracovanie do podpriečinka `output/` — originálne PNG súbory sa nikdy nemenia.
- **Kompaktné Windows 11 rozhranie (2×2 dashboard):**
  - Prehľadné 2×2 rozloženie (**Nastavenia** | **Názov**, **Kodeky a kvalita** | **SDR/HDR výstup**) a sekcia **Spracovanie** s jedným dynamickým tlačidlom (modré **Spracovať obrázky** → červené **Zastaviť** s potvrdením Áno/Nie, okamžité prerušenie worker procesu `< 50 ms` a zmazanie nedokončených temp súborov).
  - Duálny živý priebeh (`[x/y | a/b] Spracovávam HDR: zdroj.png | výstup.ext`), automatický `FileSystemWatcher` + tlačidlo Obnoviť, automatické prispôsobenie výšky okna podľa obsahu s podporou DPI (`1280×720` minimum, maximalizácia pod 1080p), úprava hodnôt kolieskom myši pri hoveri a bočná ikonová lišta v štýle Wintoys.
  - Okamžité prepínanie svetlej/tmavej/systémovej témy aj jazykov **SK / CZ / EN** bez reštartu a oddelená konfigurácia `settings_app.ini` + `settings_data.cfg`.
- **Kompletná natívna C++23 sada kodekov (`TrueHDRCore.dll` `1.1.0`, striktné `4:2:0` a adaptívne Gain Mapy):**
  - **Adaptívne ISO 21496-1 Gain Mapy (JPEG, AVIF, HEIC, JXL):** Vždy 3-kanálové (`4:2:0` pre JPEG/AVIF/HEIC, XYB so `sRGB` transferom pre JXL). Pre **`Q < 100`** sa Gain Mapa zmenší na **1/2 lineárneho rozlíšenia** (`ceil(W/2) × ceil(H/2)` cez 2×2 box priemer vo float32 `log2` priestore) s plynulou krivkou kvality (`[80..99] → Q−10`, `[75..79] → 70`, `[15..74] → Q−5`, `[10..14] → 10`, `[0..9] → Q`) pre ~3–5× menšie Gain Mapy pri vizuálne identickom HDR. Pri **`Q = 100`** ostáva **plné rozlíšenie 1:1 + `Q_gm = 100`** (v JXL bezstratový Modular).
  - **JPEG & Ultra HDR JPEG (`_HDR-GM-SF.jpg`):** 8-bit `4:2:0` sRGB `SOF0` Baseline s optimalizovaným Huffmanom a voľbou enkodéra (**`libjpeg-turbo 3.2.1`** predvolene pre najčistejšie prechody bez bandingu alebo **`jpegli 0.12`** pre ~20–30 % menšie súbory na textúrovaných scénach), plus jednoprechodový ISO 21496-1 Rec.2020 Ultra HDR (`libultrahdr 2.0.2`) so skutočným peak headroomom fotky, normovým `offset = 1/64`, striktným `4:2:0` základom aj Gain Mapou a bez duplicitných APP2 markerov.
  - **AVIF (`_HDR-PQ.avif`, `_HDR-GM-SF.avif`, `_HDR-GM-HF.avif`):** Viacvláknový `libavif 1.4.2` (`aom 3.15.3` / `dav1d 1.5.5`), 4×4 dlaždice, čisté CICP `colr(nclx)` (`1/13/1` full pri SDR bez nadbytočného ICC, `9/16/9` pri 10-bit PQ) a natívny ISO 21496-1 `tmap` Gain Map priamo v RAM (`4:2:0`, SDR-first aj Adobe HDR-first).
  - **HEIC (`_HDR-PQ.heic`, `_HDR-GM-SF.heic`, `_HDR-GM-HF.heic`):** Upravený `libheif 1.23.7` + multi-bit-depth `x265 4.3` (8+10-bit AVX2) s **512×512 grid dlaždicami** (kompatibilné s MT dekódovaním), explicitným `colr(nclx)` (`1/13/1` SDR, `9/16/9` limited-range PQ), čistým GPU HW-dekódovateľným **HEVC `Main` (`profile_idc=1`)** a **`Main 10` (`profile_idc=2`, bez RExt)**, plus natívny ISO/IEC 23008-12 **`tmap` + `altr` Gain Map** (`SDR-first` aj `HDR-first`).
  - **JPEG XL (`_HDR-PQ.jxl`, `_HDR-GM-SF.jxl`, `_HDR-GM-HF.jxl`):** Stratové VarDCT (`gaborish=1`, `effort=7`, `brotli_effort=11`) cez `libjxl 0.13.0` (kompilované cez `clang-cl` s Highway AVX-512/AVX10.2 dynamickým dispatchom) + natívny ISO 21496-1 **`jhgm` Gain Map box** (`SDR-first` aj `HDR-first`).
  - **EXR (len HDR, `_HDR.exr`):** Natívny `OpenEXR 3.5.5` lineárny 16-bit half-float enkóder (Rec.2020 `chromaticities`, `whiteLuminance = 203.0`), všetkých 14 kompresií (predvolená `LJ2K`), nezávislý od `HDR/PQ` a `HDR/GainMap`.
- **Prehľadná schéma prípon a premenovania:**
  - SDR farebný: bez prípony (alebo voliteľne **`_SDR`**) · SDR čiernobiely: `_BW` (alebo voliteľne **`_BW_SDR`**) — prepínač **Pridať príponu `_SDR`** (`sdr_suffix_enabled=false`, CLI `--sdr-suffix` / `--no-sdr-suffix`)
  - HDR/PQ: `_HDR-PQ` / `_BW_HDR-PQ` · HDR/GainMap (SDR First): `_HDR-GM-SF` / `_BW_HDR-GM-SF` · HDR/GainMap (HDR First): `_HDR-GM-HF` / `_BW_HDR-GM-HF` · HDR EXR/zdroj: `_HDR` / `_BW_HDR`
  - Prefix, automatická medzera (`Pridať medzeru`), 64-bit počítadlo (`0`–`999 999 999 999`), auto/manuálne doplnenie núl (`1`–`99` číslic) a jednoriadkový náhľad.

---

## Rýchly štart

Nie je potrebná globálna inštalácia Visual Studia ani .NET SDK — všetky vývojárske nástroje sa stiahnu lokálne do `.tools/`:

```powershell
# 1. Jednorazové stiahnutie lokálneho toolchainu (.NET 10, prenosné MSVC 14.44 + Win11 SDK, LLVM clang-cl 23.1.7, CMake, Ninja, NASM, vcpkg)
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
