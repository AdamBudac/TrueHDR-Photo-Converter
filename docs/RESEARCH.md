# 🔬 Technický výskum a rozhodnutia (`RESEARCH.md`)

Zdroje, technické overenia a kľúčové rozhodnutia projektu **TrueHDR Photo Converter**.

---

## 1. HDR formáty a porovnanie s Lightroom Classic (`2026-11-23`)

- **Zistenia z analýzy vzoriek v `temp/`:**
  - **AVIF HDR:** Lightroom exportuje 10-bit YUV 4:4:4 (`yuv444p10le`), BT.2020 primaries, SMPTE ST 2084 (PQ) transfer a BT.2020 non-constant matrix (CICP `9/16/9`).
  - **HEIC HDR:** Vyžaduje HEVC Main 10 profil, 10-bit hĺbku, Primaries 9 (Rec.2020), Transfer 16 (PQ) a Matrix 9. Nastavenie Transfer 13 v predchádzajúcom kóde spôsobovalo nesprávne zobrazenie sRGB gama krivky.
  - **Subsampling 4:2:0 vs. 4:4:4:** Používateľ potvrdil voľbu **4:2:0 10-bit** pre AVIF a HEIC z dôvodu výraznej úspory dát a hardvérovej podpory dekódovania na moderných GPU (NVIDIA NVENC/NVDEC).
  - **JPEG HDR (Ultra HDR / ISO 21496-1):** Lightroom exportuje MPF (Multi-Picture Format) obsahujúci primárny 8-bit SDR JPEG obraz a sekundárny 8-bit Gain Map JPEG obraz.
  - **EXR:** 16-bit/32-bit float formát. FFmpeg 9.1 v systémovom PATH priamo podporuje konverziu 16-bit HDR PNG do EXR (`-c:v exr -pix_fmt gbrpf16le` / `gbrpf32le`).

## 2. JPEG XL enkódovanie (VarDCT vs. Modular) a iPhone JXL HDR

- **Zistenia:**
  - `cjxl 0.13.0` podporuje VarDCT (`--modular 0`, predvolené pre lossy) aj Modular (`--modular 1`, bezstratové / palety). Pri `--quality 100` a `--modular 0` `cjxl` bezpečne prepne na Modular lossless.
  - Vo VarDCT režime `cjxl` interne prevádza vstup do psychovizuálneho priestoru **XYB**, ktorý zachováva farebné vnímanie ľudského oka s maximálnou kompresiou. Do hlavičky kontajnera JXL ukladá cieľový profil (Rec.2100 PQ).
  - **Apple iPhone & JXL:** Od iPhone 16 Pro / iOS 18+ Apple používa **JPEG XL (Lossless aj Lossy)** ako vnútornú kompresiu pre **Apple ProRAW (DNG 1.7)** vrátane plného HDR rozsahu, a na úrovni OS (iOS 18/19/26, macOS, Safari/WebKit) poskytuje natívne systémové dekódovanie aj zápis JXL (vrátane HDR). Pre bežné fotky z fotoaparátu však primárne zostáva HEIF/HEIC s Gain Mapou.

## 3. ISO 21496-1 Gain Map (Ultra HDR v2, AVIF, HEIC) vs. Klasické HDR PQ (`2026-11-23`)

- **Zistenia:**
  - Štandard **ISO/IEC 21496-1** zjednocuje HDR Gain Map metadáta naprieč **JPEG (Ultra HDR)**, **HEIC/HEIF** (`libheif 1.23+` `tmap`) aj **AVIF** (`libavif 1.4+` / `avifgainmaputil`, `libultrahdr 2.0+`).
  - **Klasické HDR PQ (10-bit single-layer):** Jeden stream v PQ/BT.2020. Menšia veľkosť (nie je druhá vrstva), priamy 10-bit HW decode na GPU (NVDEC), výborné na archiváciu a HDR-only fotogalérie; ale horší fallback na SDR obrazovkách (závisí od tone-mappingu prehliadača/OS).
  - **Gain Map HDR (ISO 21496-1: SDR base + Gain Map):** Dve vrstvy (8-bit SDR základ + nízko-rozlíšená/komprimovaná gain mapa). O ~20–50 % väčší súbor než SDR, mierne vyššia réžia pri enkódovaní/dekódovaní (2 dekódovania + GPU/CPU shader kompozícia), ale **100 % spätná kompatibilita** s akýmkoľvek SDR displejom a dynamické prispôsobenie presnému HDR headroomu displeja. Do budúcnosti sa pre web, mobily a zdieľanie stáva hlavným štandardom Gain Map (ISO 21496-1), zatiaľ čo 10/16-bit PQ zostáva dôležité ako master/archív a pre video/NVDEC workflowy.

## 4. OpenEXR vzorka z Photoshopu (`Audi A7 40_HDR.exr`) a benchmark FFmpeg kompresií (`2026-11-23`)

- **Overenie Photoshop EXR cez `exrheader` / `exrinfo` (OpenEXR 3.5.4):**
  - Formát: OpenEXR verzia 2, `scanlineimage`, 3852 × 4815, 3 kanály (`R`, `G`, `B`) v **16-bit half-float**, kompresia **PIZ** (bezstratová wavelet kompresia v blokoch po 32 scanlines), lineárna prenosová krivka.
- **Benchmark 16-bit half-float EXR kompresií (oficiálny OpenEXR 3.5.4 `exrmetrics -z all`) vs. moderné kodeky na `Audi A7 82_HDR.png` (6000 × 4000 = 24 MPx, vstupný 16-bit PNG = 70,21 MiB / 24,54 bpp):**
  - *EXR Bezstratové (Lossless):* `piz` **60,17 MiB** (21,03 bpp, najmenší lossless EXR), FFmpeg `zip16` **63,30 MiB** (22,12 bpp, najmenší v samotnom FFmpeg a rýchle čítanie 0,24 s), OpenEXR `zip` **64,47 MiB** (22,53 bpp), `zips` **66,18 MiB**, `zstd` **68,23 MiB**, `htj2k256` **70,61 MiB**, `rle` **103,05 MiB**, `none` **137,39 MiB** (48,02 bpp).
  - *EXR Stratové (Lossy):* `lj2k` (lossy HTJ2K, OpenEXR 3.5) **10,95 MiB** (3,83 bpp), `dwab` (DCT 256-line, def=45) **13,85 MiB** (4,84 bpp), `dwaa` (DCT 32-line, def=45) **14,10 MiB** (4,93 bpp), `b44a` **58,07 MiB** (20,30 bpp).
  - *Porovnanie s HDR foto kodekmi (tá istá 24 MPx fotka):* JXL `q=100` lossless **45,91 MiB** (16,05 bpp), HEIC PQ `q=90` **6,07 MiB** (2,12 bpp), Ultra HDR JPEG `q=90` **4,89 MiB** (1,71 bpp), AVIF PQ `q=90` **2,11 MiB** (0,74 bpp), JXL VarDCT `q=90` **1,43 MiB** (0,50 bpp).
- **Farebný priestor a transfer EXR:**
  - OpenEXR je čisto **lineárny floating-point** formát (nemá PQ krivku ani GainMap). Pri prevode z 16-bit Rec.2020 PQ PNG je nevyhnutné použiť `zscale=pin=bt2020:tin=smpte2084:min=gbr:rin=full:p=bt2020:t=linear:m=gbr:r=full` na presnú EOTF linearizáciu pri zachovaní Rec.2020 gamutu.
  - Atribút `chromaticities` pre Rec.2020 (`0.708 0.292 0.170 0.797 0.131 0.046 0.3127 0.3290`) FFmpeg sám nezapisuje; ak je na `PATH` prítomný oficiálny `exrstdattr`, aplikácia ho voliteľne doplní do EXR hlavičky.
- **Poznámka k budúcemu JXL a HEIC GainMap:**
  - Keďže `cjxl 0.13.0` ani nainštalovaný `heif-enc` (`libheif 1.23.4`, bez experimentálneho PR #1503 `tmap` API) a `ultrahdr_app 1.5.1` zatiaľ nemajú stabilnú Windows CLI podporu pre ISO 21496-1 Gain Map, HDR JXL aj HDR HEIC sa zatiaľ vždy generujú iba raz ako `_HDR-PQ.jxl` / `_HDR-PQ.heic`, ak je zapnutý aspoň jeden z HDR checkboxov (`HDR/PQ` alebo `HDR/GainMap`). Po pridaní podpory (`libultrahdr v2.x` / `libheif` `tmap` pre HEIC a budúce `cjxl` pre JXL) sa toto správanie jednoducho rozdelí na samostatné `_HDR-PQ` a `_HDR-GM` výstupy rovnako ako pri AVIF.

## 5. Natívne `C++23` jadro, oprava HEVC `Main 10` (`profile_idc=2`), `tmap`, `jhgm` a prenosný WinUI 3 toolchain (`2026-12-03`)

- **Príčina HEVC `RExt (profile_idc = 4)` namiesto `Main 10 (profile_idc = 2)` v `x265`:**
  - Pri analýze zdrojového kódu `x265/source/encoder/level.cpp` sa zistilo, že aj pri nastavení `full_range_flag = 0` a `--profile main10` akákoľvek konfigurácia s `param.totalFrames == 1` alebo `param.keyframeMax <= 1` zapne `intraConstraintFlag = true`, čím `x265` potichu prepne 10-bit stream na profil `Profile::MAINREXT (profile_idc = 4)` (ktorý GPU HW dekodéry ako D3D11VA / NVDEC / QSV neakcelerujú).
  - Oprava v našom vcpkg overlayi `native/vcpkg-overlays/libheif/portfile.cmake` (`encoder_x265.cc`): nastavenie `main`/`main10`, `totalFrames = 0`, `keyframeMax = 250`, `bframes = 0`, `lookaheadDepth = 0`, `bRepeatHeaders = 1` generuje čisté jedno-snímkové IDR dlaždice (512×512) so skutočným **`Main (profile_idc = 1)`** (8-bit SDR) a **`Main 10 (profile_idc = 2)`** (10-bit limited-range Rec.2020 PQ).
- **ISO 21496-1 `tmap` (HEIC/AVIF) vs. `jhgm` (JXL) binárna serializácia:**
  - HEIF/AVIF `tmap` box začína extra hlavičkovým bajtom `uint8 version = 0` pred štruktúrou `GainMapMetadata` (overené v `libavif 1.4.2/src/write.c`).
  - JXL `jhgm` box tento extra `tmap` bajt **neobsahuje** (overené priamo v `libjxl 0.13.0/lib/extras/gain_map.cc`): začína `u8 jhgm_version = 0`, `be16 meta_sz`, čistými `GainMapMetadata`, `u8 ce_sz`, presným LSB-first JXL `ColorEncoding` (`{0x01}` pre sRGB / `{0x90, 0x47, 0x0F}` pre BT.2100 PQ D65 Relative), `be32 alt_icc_sz = 0` a nahým JXL codestreamom Gain Mapy, pridaným cez `JxlEncoderAddBox(enc, "jhgm", ...)`.
- **Jednotná ISO 21496-1 Gain Map matematika a Adobe `HDR-first`:**
  - Použitím normového ofsetu `offset_sdr = offset_hdr = 1/64 = 0,015625` a reálneho vrcholového jasu scény (`max(205, peak_nits) / 203`) namiesto stropu `49,26` (10 000 nitov) sa odstránil banding a stmavenie v prísnych ISO 21496-1 prehliadačoch (5–7× vyššia presnosť 8-bit Gain Mapy).
  - Pre **AVIF, HEIC (`tmap`) a JXL (`jhgm`)** je v `TrueHDRCore.dll` podporovaný predvolený smer **`sdr_first`** (8-bit SDR základ + zosilňovacia Gain Mapa) aj voliteľný **Adobe `hdr_first`** (10-bit/PQ Rec.2020 základ + stlmovacia Gain Mapa do SDR), pri striktnom dodržaní `4:2:0` subsamplingu (okrem natívneho JXL XYB).
- **Build WinUI 3 bez globálneho Visual Studia:**
  - `Microsoft.WindowsAppSDK 2.7.0` + `Microsoft.Windows.SDK.BuildTools.MSIX 1.7.261201100` umožňuje čistý `dotnet build` / `dotnet publish` s lokálnym `.tools/dotnet/` (`.NET 10.0.404`) bez inštalácie VS IDE, za podmienky, že `NUGET_PACKAGES` leží na rovnakom disku (`.tools/nuget/`), aby `makepri.exe` nenarazil na chybu krížovej cesty `PRI252`.

## 6. Audit kodekov Python vs. C++23 a detekcia PNG HDR metadát (`2026-12-04`)

- **Rozhodnutie o zrušení Python edície (`v5.0.0`):**
  - Overenie `pillow-heif 1.8.1`, `imagecodecs 2026.11.11`, `heif-enc 1.23.4` a `cjxl 0.13.0` potvrdilo, že v čistom Pythone ani cez dostupné CLI nástroje nemožno zapisovať ISO/IEC 23008-12 HEIC `tmap` Gain Mapy ani ISO 21496-1 JPEG XL `jhgm` Gain Mapy (v oboch smeroch `-SF` aj `-HF`), a AVIF Gain Map stále vyžaduje externý `avifgainmaputil.exe`.
  - Projekt bol preto pre `v5.0.0` zjednotený výhradne na natívnu Windows 11 architektúru (`.NET 10` + `WinUI 3` + `C++23 TrueHDRCore.dll`) priamo v root priečinku repozitára.
- **Reálne PNG HDR metadáta (`HDRFrame` vs. `Lightroom`):**
  - Analýza 17 reálnych HDR screenshotov z `HDRFrame` potvrdila prítomnosť štandardných PNG 3rd Edition hlavičiek pred `IDAT`: `IHDR` 16-bit RGB, `cICP` (`primaries=9`, `transfer=16` PQ, `matrix=0`, `full_range=1`), `cLLI` (reálne `maxCLL`/`maxFALL`) a `iCCP` (`RGB_D65_202_Rel_PeQ`), bez `_HDR` v názve súboru.
  - Nový `PngMetadataInspector` číta len PNG hlavičky pred `IDAT` (priorita: `cICP` → ICC `cicp` tag → `cLLI`/`mDCV` → názov `iCCP` → `sRGB` → fallback `_HDR` v názve), čím spoľahlivo deteguje HDR fotky z Lightroomu aj screenshoty z HDRFrame pri zachovaní `_BW` triedenia.

## 7. `jpegli` vs. `libjpeg-turbo`, adaptívne Gain Mapy, hybridný `clang-cl` SIMD a rozhodnutie k Ultra HDR XMP (`2026-12-14` – `2026-12-15`)

- **Porovnanie `jpegli 0.12` vs. `libjpeg-turbo 3.2.1` (8-bit `4:2:0` sRGB `SOF0` Baseline + optimalizovaný Huffman):**
  - Vizuálny aj metrický test na 24 Mpx SDR fotkách (`Q = 90 / 95 / 98 / 99`) potvrdil, že `jpegli` je porovnateľne rýchly (`~0–25 %`) a prináša o **22–31 % menšie súbory**, no jeho psychovizuálna adaptívna kvantizácia (`zero-bias`) spôsobuje na hladkých prechodoch (obloha, lesklý lak, štúdiové pozadia) viditeľnejší banding než `libjpeg-turbo`.
  - **Rozhodnutie:** `libjpeg-turbo` ostáva predvoleným enkodérom; `jpegli` bol zapojený ako samostatný `vcpkg` overlay (`google/jpegli`, exportujúci `jpegli_*` API s rovnakým `JPEG_LIB_VERSION=62` ABI bez kolízie symbolov) ako voliteľná položka v GUI/CLI/konfigu pre oba režimy (SDR JPEG aj Ultra HDR JPEG).
- **Adaptívne 1/2 Gain Mapy (`Q < 100`) a plné `1:1` pri `Q = 100`:**
  - Pri plnom rozlíšení `6000×4000` a `Q = 99` zaberala samotná 3-kanálová Gain Mapa v Ultra HDR JPEG až `8,85 MB` z `14,66 MB`, pretože logaritmus v tmavých tieňoch zosilňoval senzorový mikrošum.
  - Lineárnym zmenšením na `1/2` (`ceil(W/2) × ceil(H/2)`, preskočené pre `min(W, H) < 128` kvôli 1 % tolerancii pomeru strán v `libultrahdr`) cez `float32 log2` 2×2 box priemerovanie pred `min/max` + monotónnou krivkou `compute_gain_map_quality(Q)` (`[80..99]→Q−10`, `[75..79]→70`, `[15..74]→Q−5`, `[10..14]→10`, `[0..9]→Q`) klesla Gain Mapa v 24 Mpx `Q=99` teste na **`0,38 MB`** (**23,3× menšia**, celkovo `6,19 MB` namiesto `14,66 MB`) pri zachovaní plného `1:1` + `Q_gm = 100` pri `Q = 100`.
  - V JXL bolo označenie kodestreamu Gain Mapy prepnuté z `LINEAR` na `JXL_TRANSFER_FUNCTION_SRGB` pre rovnomerné XYB rozloženie presnosti.
- **Normalizácia vstupných PNG a čisté SDR AVIF `colr(nclx)`:**
  - `png_io.cpp` rieši 0 % režijný fast-path pre sRGB a Rec.2020 PQ; nekanonické SDR PNG (`Display P3`, `Adobe RGB`, `ProPhoto`) konvertuje 16-bitovo cez `lcms2` do sRGB a HDR PNG (`BT.2100 HLG`, `Display P3 PQ`, `BT.709 PQ`) prevádza analyticky vo float32 priamo do 16-bit Rec.2020 PQ (bez orezania jasov v `lcms2` PCS).
  - SDR AVIF emituje výhradne čisté CICP `colr(nclx) = 1/13/1` full range bez nadbytočného `colr(prof)` ICC, zjednotene s ostatnými formátmi.
- **Hybridný lokálny `LLVM/clang-cl 23.1.7` + `MSVC 14.44` a dynamický runtime SIMD dispatch:**
  - Pre `highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr` a `TrueHDRCore.dll` sa používa prenosný `.tools/llvm/` (`clang-cl 23.1.7` + `lld-link`, `-Xclang -O3`); pre NASM/Meson porty (`x265`, `dav1d`, `libjpeg-turbo`, `libheif`, `libavif`, `lcms`) a `openexr` (ne-atribútované MSVC intrinziky v `OpenEXRCore/internal_zip.c`) ostáva `.tools/msvc/` (`MSVC 14.44`).
  - `dumpbin /SYMBOLS` potvrdil odomknutie plného runtime dynamického dispatchu **`SSE2 / SSE4 / AVX2 / AVX3_DL / AVX3_ZEN4 / AVX3_SPR / AVX10_2`** v `jxl.lib`, `jpegli.lib` a `hwy.lib` pri **`0`** statických prepínačoch `/arch:AVX512` / `/arch:AVX10` / `-march=` / `-mapxf` (plná kompatibilita aj s AVX2 a staršími CPU).
- **Rozhodnutie k Ultra HDR JPEG XMP a legacy `hdrgm:` (Možnosť 0):**
  - `libultrahdr 2.0.2` (Scenario 4) zámerne zapisuje iba moderný štandard **ISO 21496-1 `APP2` + CIPA DC-007 `MPF`** (`UHDR_WRITE_ISO=ON`, `UHDR_WRITE_XMP=OFF`) a v primárnom JPEG nekopíruje `APP1 XMP`.
  - Analýza podpory v roku 2026 potvrdila, že čistý ISO 21496-1 natívne dekódujú Chrome/Edge, Apple Safari/Fotky (iOS 18+, macOS 15+), Android 15/16+, Adobe Lightroom/ACR aj Google Photos. Legacy `hdrgm:` 1.0 navyše nepodporuje `use_base_color_space` (Rec.2020) a Android 14 parser nečíta 3-kanálové `<rdf:Seq>`. Používateľ schválil **Možnosť 0** — ponechať referenčný `libultrahdr 2.0.2` muxer bez zásahov a bez krehkého binárneho/XML patchovania.
- **Forenzná analýza posunu zelených tieňov (`v5.1.1` / `TrueHDRCore 1.1.1`, `2026-12-15`):**
  - V `color_math.hpp` (`rgb8_to_yuv420_bt709_full`) spôsobovalo `0.5f * 255.0f = 127.5` namiesto ITU-T H.273 `128.0` systematický posun `dCb = −0,61, dCr = −0,44` → `d(B−G) = −1,26` (`718/720` blokov) v `SDR.heic` a `−1,54` v `HDR-GM-SF.heic`. Oprava na `128.0f + u * 255.0f` posun úplne odstránila (`dCb = +0,11`, `d(B−G) = +0,22`, `1/720` zelených blokov).
  - Nezávislé `min_ev` na kanál v `iso21496.hpp` kódovalo nulový gain (`SDR == HDR`) ako tmavooranžový pixel `(64, 26, 14)`, kde JXL XYB (`sRGB` transfer) posúval `B = 14 → 15,78` (`+1,33` do modra v tieňoch). Zjednotením `[min_all, max_all]` naprieč R/G/B (pri zachovaní `is_multichannel = true`) sa nulový gain kóduje ako neutrálna sivá `(64, 64, 64)` (`Cb = Cr = 128`, `X = 0, B−Y = 0`), čím `HDR-GM-SF.jxl` aj `HDR-GM-HF.*` dosiahli `d(B−G) = 0,00` (`0/720` blokov) a HEIC/JPEG Gain Mapy sa zmenšili o ~70–500 KB.
  - Mierny zvyškový posun (`+0,20..+0,36`) v 8-bit `4:2:0` `SDR.avif` / `SDR.jpg` / `SDR.heic` je daný fyzikou 8-bitovej `Cb` kvantizácie v hlbokých tieňoch (`Y = 5..11`), kde 1 krok `Cb` znamená skok `+2,04` v `B−G`; 10-bit `HDR-PQ.*`, `SDR.jxl` a `EXR` majú `0/720` posunutých blokov.

## 8. Zdroje a špecifikácie

- [LLVM / clang-cl](https://github.com/llvm/llvm-project) v23.1.7 (`x86_64-pc-windows-msvc`, `lld-link`)
- [libjpeg-turbo](https://github.com/libjpeg-turbo/libjpeg-turbo) v3.2.1
- [google/jpegli](https://github.com/google/jpegli) v0.12 (custom vcpkg overlay)
- [libjxl](https://github.com/libjxl/libjxl) v0.13.0
- [libheif](https://github.com/strukturag/libheif) v1.23.7 (custom overlay)
- [x265](https://bitbucket.org/multicoreware/x265_git) v4.3 (multi-bit-depth 8+10-bit AVX2 overlay)
- [libavif](https://github.com/AOMediaCodec/libavif) v1.4.2 (`aom` v3.15.3, `dav1d` v1.5.5)
- [libultrahdr](https://github.com/google/libultrahdr) v2.0.2
- [OpenEXR](https://github.com/AcademySoftwareFoundation/openexr) v3.5.5 (`openjph` v0.32.0, `Imath` v3.2.3)
- [LittleCMS](https://github.com/mm2/Little-CMS) v2.19.1
- [PNG Third Edition (`cICP`, `cLLI`, `mDCV`)](https://www.w3.org/TR/png-3/) & [ITU-T H.273 / ISO 23091-2](https://www.itu.int/rec/T-REC-H.273) – Kódy CICP pre Primaries, Transfer a Matrix
- ISO/IEC 21496-1 & ISO/IEC 23008-12 (`tmap` / `altr`) – Gain map metadata & HEIF tone mapping derived items
