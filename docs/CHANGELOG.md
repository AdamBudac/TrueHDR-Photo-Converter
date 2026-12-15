# 📜 História zmien (`CHANGELOG.md`)

Všetky podstatné zmeny v projekte **TrueHDR Photo Converter** sa zaznamenávajú v tomto súbore.
Formát vychádza z [Keep a Changelog](https://keepachangelog.com/en/1.0.0/) a projekt dodržiava [Sémantické verzovanie](https://semver.org/).

---

## [2026-12-15] — Automatické čistenie lokálneho toolchainu (`.tools/`), orezanie LLVM a vývojárska dokumentácia veľkosti workspace

**Súbory zmenené:**
- `scripts/bootstrap-tools.ps1` –
  - ✅ Pridané automatické čistenie dočasných inštalačných archívov po rozbalení (`.tools/_downloads/`, `.tools/downloads/`, `.tools/dotnet-install.ps1`).
  - ✅ Pridaná funkcia `Prune-PortableLlvm`, ktorá oreže `.tools/llvm/` z `~3,98 GB` na **`~304 MB`** (ponechá iba 8 potrebných build nástrojov `clang-cl`, `lld-link`, `llvm-lib`, `llvm-ar`, `llvm-rc`, `llvm-mt`, `llvm-ranlib`, `llvm-nm` + `lib/clang/` pre compiler intrinsics a runtime builtins; odstráni ~137 nepoužívaných EXE/DLL a LLVM-dev hlavičky/knižnice).
  - ✅ Pridaný voliteľný prepínač `-CleanCaches`, ktorý navyše odstráni jednorazové `vcpkg` cache (`.tools/vcpkg/{buildtrees,packages,downloads}`) a zobrazí uvoľnené miesto a aktuálnu veľkosť `.tools/`.
- `scripts/build-all.ps1` –
  - ✅ Pridané `--clean-buildtrees-after-build --clean-packages-after-build` pri `vcpkg install` a následné zmazanie `.tools/vcpkg/downloads/` po úspešnej inštalácii natívnych knižníc.
  - ✅ Pridaný voliteľný prepínač `-CleanCaches` (spustí `bootstrap-tools.ps1 -CleanCaches` po dokončení buildu/publikácie) a `-DCMAKE_CXX_SCAN_FOR_MODULES=OFF` pri CMake konfigurácii.
- `native/TrueHDRCore/CMakeLists.txt`, `native/triplets/clang-cl-toolchain.cmake` –
  - ✅ Pridané `CMAKE_CXX_SCAN_FOR_MODULES=OFF`, aby CMake `4.5+` pri C++23 bez modulov (`import std;`) nehľadal orezaný `clang-scan-deps.exe`.
- `docs/{README-DEVELOPER,README-AI-AGENT,TECH-STACK,CHANGELOG}.md` –
  - ✅ Doplnená sekcia o veľkosti lokálneho vývojového workspace (`~5,2 GB` celkom / `~3,94 GB` `.tools/` vs. `~2,3 MB` repozitár), automatickom čistení archívov/vcpkg/LLVM, prepínači `-CleanCaches` a `CMAKE_CXX_SCAN_FOR_MODULES=OFF`.

**Detaily:**
- ✅ Spustenie `pwsh -File .\scripts\bootstrap-tools.ps1 -CleanCaches` uvoľnilo **`9 052,9 MB`** (`~8,85 GB`):
  - Celý priečinok projektu: **`14,03 GB` → `5,18 GB`**
  - `.tools/`: **`12,78 GB` (`89 361` súborov) → `3,94 GB` (`39 696` súborov)**
  - `.tools/llvm/`: **`3,98 GB` → `304,31 MB`**
  - `.tools/vcpkg/`: **`3,85 GB` → `36,28 MB`**

**Postup overenia:**
- `pwsh -File .\scripts\bootstrap-tools.ps1 -CleanCaches`
- Zmazanie `native/build/CMakeCache.txt` + `native/build/CMakeFiles` a plný čistý rebuild: `pwsh -File .\scripts\build-all.ps1`

**Overené:**
- `pwsh -File .\scripts\bootstrap-tools.ps1 -CleanCaches`: **PASS** (exit 0), uvoľnených **`9 052,9 MB`**, potvrdené úplné odstránenie všetkých 5 dočasných priečinkov (`.tools/{_downloads,downloads}` a `.tools/vcpkg/{buildtrees,packages,downloads}`).
- Čistý CMake reconfigure + rebuild `pwsh -File .\scripts\build-all.ps1` s orezaným `.tools/llvm/` (`304 MB`): **PASS** (exit 0), `clang-cl 23.1.7` skompiloval všetkých `42/42` C++ cieľov (`TrueHDRCore.dll` + `libultrahdr`), `truehdr_core_test.exe` **`ALL C++23 TRUEHDRCORE CODEC CHECKS PASSED!`**, `.NET 10` WinUI 3 **`0 Warning(s), 0 Error(s)`**, `xUnit` **`32/32 PASSED`**.

---

## [2026-12-15] — Verzia `5.1.1` (`TrueHDRCore 1.1.1`): Oprava stredu chrominancie 8-bit HEIC (`128.0`), zjednotené hranice Gain Máp a aktualizácia webu

**Súbory zmenené:**
- `native/TrueHDRCore/{src/color_math.hpp,src/iso21496.hpp,src/truehdr_api.cpp,tests/core_smoke_test.cpp}` –
  - ✅ Opravený stred chrominancie `Cb`/`Cr` v `rgb8_to_yuv420_bt709_full` (`color_math.hpp:337-341`) z `0.5f * 255.0f` (`127.5`) na normových **`128.0f`** podľa ITU-T H.273 — odstránený systematický zelený posun (`dCb = −0,61`, `d(B−G) = −1,26` až `−1,68`) v `SDR.heic` aj `HDR-GM-SF.heic`.
  - ✅ Zjednotené rozsahové hranice `[min_all, max_all]` naprieč 3 kanálmi v `compute_iso21496_gain_map` (`iso21496.hpp:149-163`) pri zachovaní plnej 3-kanálovej (`is_multichannel = true`) presnosti: oblasti s nulovým gainom (`SDR == HDR`, napr. tmavé tiene) sa kódujú ako presná neutrálna sivá `(v, v, v)` (`Cb = Cr = 128`, `X = 0, B−Y = 0` v JXL XYB), čo eliminuje modrý posun v `HDR-GM-SF.jxl` (`B` drift v Gain Mape `+1,33 → 0,00`) aj chromatickú chybu Gain Mapy v AVIF, HEIC a JPEG, pričom zmenšuje veľkosť Gain Map súborov.
  - ✅ Zvýšená verzia natívneho jadra na **`TrueHDRCore 1.1.1`** a doplnené unit testy v `core_smoke_test.cpp` (neutrálny `Cb/Cr == 128` pre sivú a neutrálna sivá `(R==G==B)` pre nulový gain).
- `src/TrueHDR.Core/{TrueHDR.Core.csproj,Services/UpdateChecker.cs}`, `src/TrueHDRPhotoConverter/{TrueHDRPhotoConverter.csproj,MainWindow.xaml.cs}`, `tests/TrueHDR.Core.Tests/SettingsStoreTests.cs` – Zvýšená verzia aplikácie na **`5.1.1`** (`FileVersion = 5.1.1.0`, `BundledLibraries` `TrueHDRCore 1.1.1`).
- `web/{index.html,app.js,version.json}`, `README.md`, `AGENTS.md`, `docs/{README-SK,README-CZ,README-USER,README-USER-SK,README-USER-CZ,SPEC,TECH-STACK,README-DEVELOPER,README-AI-AGENT,IMPLEMENTATION_PLAN,RESEARCH,CHANGELOG}.md` – Zosynchronizovaná verzia **`5.1.1`** (`TrueHDRCore 1.1.1`, `40.9 MB` ZIP) a dokumentácia zjednotených hraníc Gain Máp.

**Detaily:**
- ✅ Porovnávacie meranie na všetkých 15 výstupoch 24 Mpx fotky v `temp/output/` (`Q = 95`, `libjpeg-turbo`) v čistom tmavozelenom lesnom pozadí (`y = 0..1200`, 720 blokov `100×100`):
  - **`SDR.heic`:** surové YUV `dCb = −0,61 → +0,11`, `dCr = −0,44 → −0,04`; farebný posun `d(B−G) = −1,26` (`718/720` zelených blokov) → **`+0,22`** (`1/720`).
  - **`HDR-GM-SF.jxl` / `HDR-GM-HF.jxl`:** Gain Mapa v nulovom pozadí presne `[64,00, 64,00, 64,00]` / `[191,95, 191,95, 191,95]`, rekonštruované tiene **`d(B−G) = 0,00`** (`0/720` posunutých blokov oproti predošlým `+0,23` / `+0,25`).
  - **`HDR-GM-SF.avif` / `HDR-GM-HF.avif`:** surová chrominancia Gain Mapy presne `Cb = 128,00, Cr = 128,00` (`0,00` pridaný posun Gain Mapou); `HDR-GM-HF.avif` `0/720` posunutých blokov.
  - **`HDR-GM-SF.heic` / `HDR-GM-HF.heic`:** Gain Mapa `[64,00, 63,99, 64,00]` / `[191,95, 191,95, 191,95]`, `HDR-GM-SF.heic` zmenšený z `9,67 MB → 9,17 MB` (`−506 KB`), `HDR-GM-HF.heic` z `6,93 MB → 6,44 MB` (`−484 KB`), `HDR-GM-SF.heic` `d(B−G)` opravené z `−1,54 → +0,22`.
  - **`HDR-GM-SF.jpg`:** Gain Mapa `[80,54, 80,78, 80,29]`, zmenšený z `4,03 MB → 3,96 MB`, `0/720` modro posunutých blokov (`d(B−G) = −0,13`).
  - **`HDR-PQ.{jxl,avif,heic}`, `SDR.jxl`, `HDR.exr`:** všetky **`0/720`** posunutých blokov (`d(B−G) = 0,00..+0,03`).

**Postup overenia:**
- `pwsh -File .\scripts\build-all.ps1 -Publish`
- `.\dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --version` a `--cli --input .\temp --overwrite` (`Q = 95`, `libjpeg-turbo`)
- Forenzná analýza všetkých 15 výstupov v `temp/output/` voči `audinka 1_SDR.png` a `audinka 1_HDR.png` + vizuálna kontrola 6× zosilnenej montáže tieňov a validácia `web/`

**Overené:**
- `pwsh -File .\scripts\build-all.ps1 -Publish`: **PASS** (exit 0), `truehdr_core_test.exe` **ALL C++23 TRUEHDRCORE CODEC CHECKS PASSED** (vrátane `BT.709 128 + neutral GM`), `.NET 10` WinUI 3 **0 Warning(s), 0 Error(s)**, `xUnit` **32/32 PASSED** (`3,63 s`), publikácia `dist/TrueHDRPhotoConverter/` (141 súborov, `113,27 MB`) a `dist/TrueHDRPhotoConverter-v5.1.1-win-x64.zip` (**`40,87 MB`**).
- `TrueHDRPhotoConverter.exe --cli` (`v5.1.1 | TrueHDRCore 1.1.1`, `Q = 95`, `libjpeg-turbo`): **15/15 succeeded (0 recovered, 0 failed)** v `temp/output/`, potvrdená oprava HEIC aj všetkých Gain Máp.

---

## [2026-12-14] — Verzia `5.1.0` (`TrueHDRCore 1.1.0`): Adaptívne 1/2 Gain Mapy, normalizácia vstupných PNG, voliteľná prípona `_SDR`, čisté SDR AVIF CICP a hybridný `clang-cl 23.1.7` + `MSVC 14.44` engine

**Súbory zmenené:**
- `native/TrueHDRCore/{CMakeLists.txt,src/common.hpp,src/color_math.hpp,src/iso21496.hpp,src/png_io.cpp,src/jpeg_encoder.cpp,src/avif_encoder.cpp,src/heic_encoder.cpp,src/jxl_encoder.cpp,src/truehdr_api.cpp,tests/core_smoke_test.cpp}` –
  - ✅ Zvýšená verzia jadra na **`TrueHDRCore 1.1.0`** a pridaná `-Xclang -O3` optimalizácia pre `clang-cl` Release build (bez statických `/arch:AVX512`/`AVX10` príznakov).
  - ✅ Adaptívne 3-kanálové ISO 21496-1 Gain Mapy naprieč JPEG, AVIF, HEIC (`tmap`) aj JXL (`jhgm`): pri `Q < 100` (a `min(W, H) >= 128`) sa Gain Mapa zmenší na `1/2` lineárneho rozlíšenia (`ceil(W/2) × ceil(H/2)`) cez `float32 log2` 2×2 box priemerovanie pred `min/max` normalizáciou a použije monotónnu krivku `compute_gain_map_quality(Q)` (`[80..99]→Q−10`, `[75..79]→70`, `[15..74]→Q−5`, `[10..14]→10`, `[0..9]→Q`); pri `Q = 100` ostáva plné `1:1` rozlíšenie a `Q_gm = 100` (bezstratový Modular v JXL). V JXL Gain Mapa používa `sRGB` prenosovú funkciu pre rovnomerné XYB rozloženie presnosti; v AVIF sú dlaždice bezpečne ohraničené pri zmenšenej Gain Mape `< 256 px`.
  - ✅ Automatická normalizácia farebného priestoru vstupných PNG v `png_io.cpp`: SDR (`Display P3`, `Adobe RGB`, `ProPhoto`, `Rec.2020`, `cHRM`) → kanonický `sRGB` cez `cICP` maticu alebo 16-bit `lcms2` transformáciu (0 % réžia na sRGB/netagovaných PNG cez 6-bodový identity probe); HDR (`BT.2100 HLG` s OOTF `γ = 1.2` pri `1000 nit / 203 nit`, `Display P3 PQ`, `BT.709 PQ`) → analyticky do kanonického 16-bit `Rec.2020 PQ`.
  - ✅ Čisté SDR AVIF v `avif_encoder.cpp` (`include_icc = false`): zapisuje výhradne `colr(nclx) 1/13/1` full range bez redundantného `colr(prof)` ICC.
  - ✅ `libultrahdr` Scenario 4 muxovanie v `jpeg_encoder.cpp` ponechané bez zmeny.
- `scripts/{bootstrap-tools,use-tools-env,build-all}.ps1`, `native/triplets/{clang-cl-toolchain.cmake,x64-windows-portable.cmake}`, `native/vcpkg-overlays/jpegli/CMakeLists.txt` –
  - ✅ Pridaný prenosný `LLVM/clang-cl 23.1.7` (`lld-link`, `llvm-lib`) do `.tools/llvm/` v hybridnom zapojení s `MSVC 14.44` (`clang-cl`: `highway`, `libjxl`, `jpegli`, `aom`, `openjph`, `imath`, `libpng`, `libultrahdr`, `TrueHDRCore.dll`; `MSVC`: `openexr`, `x265`, `dav1d`, `libjpeg-turbo`, `libheif`, `libavif`, `lcms`, atď.) s čisto dynamickým runtime SIMD dispatchom (`SSE2/SSE4/AVX2/AVX3_DL/AVX3_ZEN4/AVX3_SPR/AVX10_2`).
  - ✅ V `scripts/build-all.ps1` opravené čistenie `$distDir` pri `-Publish` (maže obsah priečinka namiesto odstránenia samotného priečinka, ak ho drží otvorený Prieskumník).
- `src/TrueHDR.Core/{TrueHDR.Core.csproj,Models/AppSettings.cs,Services/{FileClassifier,FileRenamer,ConversionPipeline,BatchProcessor,PngMetadataInspector,SettingsStore,UpdateChecker}.cs,Cli/CliRunner.cs}`, `src/TrueHDRPhotoConverter/{TrueHDRPhotoConverter.csproj,MainWindow.xaml,MainWindow.xaml.cs,Services/LocalizationService.cs}`, `web/version.json` –
  - ✅ Zvýšená verzia aplikácie na **`5.1.0`** (`FileVersion = 5.1.0.0`, `BundledLibraries` aktualizované na `TrueHDRCore 1.1.0`).
  - ✅ Pridaná voliteľná prípona **`_SDR`** (`SdrSuffixEnabled`, predvolene `false`): inline zaškrtávacie pole *Pridať príponu _SDR* vedľa `SDR` v karte *SDR/HDR výstup* (EN / SK / CZ), ukladanie `sdr_suffix_enabled` v `settings_data.cfg`, CLI prepínače `--sdr-suffix` / `--no-sdr-suffix`, kanonické idempotentné poradie `_BW_SDR` (nikdy `_SDR_SDR`), rozpoznávanie existujúcich `_SDR`/`_BW_SDR`/`_SDR_BW` vstupov pri párovaní s HDR a logovanie normalizovaných farebných priestorov PNG (`PngMetadataInspector.InspectColorInfo`) v `BatchProcessor` *(náhľad názvu v sekcii Názov zobrazuje len základný vzor bez `_SDR`/`_HDR` prípon)*.
- `tests/TrueHDR.Core.Tests/{ClassifierAndRenamerTests,SettingsStoreTests,NativeInteropPipelineTests}.cs` – Doplnené testy pre `_SDR`/`_BW_SDR` sufixy, párovanie s `_HDR`, oznámenia normalizácie PNG farebných priestorov, CLI `--sdr-suffix`/`--no-sdr-suffix`, `settings_data.cfg` round-trip a verziu `5.1.0` (celkovo 32 xUnit testov).
- `README.md`, `AGENTS.md`, `docs/{README-SK,README-CZ,README-USER,README-USER-SK,README-USER-CZ,SPEC,TECH-STACK,README-DEVELOPER,README-AI-AGENT,IMPLEMENTATION_PLAN,RESEARCH,CHANGELOG}.md` – Synchronizácia všetkých živých dokumentov na `v5.1.0` a `TrueHDRCore 1.1.0` vrátane rozhodnutia k Ultra HDR JPEG XMP (Možnosť 0 — referenčný `libultrahdr 2.0.2` bez zásahu) a etapy 6 (bez zásahu do `docs/TODO.md`).
- `web/{index.html,app.js,version.json}`, `web/assets/screenshot-{en,sk,cs}-{dark,light}.png`, `scripts/capture-web-screenshots.ps1` – Aktualizácia statickej webstránky na **`v5.1.0`** (`40.9 MB` ZIP) v EN / SK / CZ: doplnený hybridný `LLVM clang-cl 23.1.7 + MSVC 14.44` dynamický SIMD dispatch, voliteľný `jpegli 0.12` / `libjpeg-turbo 3.2.1`, adaptívne 1/2 Gain Mapy (`Q = 100` 1:1 bezstratové), normalizácia farebného priestoru PNG, čisté SDR AVIF `colr(nclx)`, voliteľná prípona `_SDR` a všetkých 6 čerstvých `v5.1.0` WinUI 3 screenshotov (`1266×816`, vylepšený `capture-web-screenshots.ps1` cez `PrintWindow(PW_RENDERFULLCONTENT)` nezávislý od popredia).

**Detaily:**
- ✅ `dumpbin /SYMBOLS` potvrdil odomknutie `AVX3_DL`, `AVX3_ZEN4`, `AVX3_SPR` a `AVX10_2` dynamického runtime dispatchu v `jxl.lib`, `jpegli.lib` a `hwy.lib` (pri `0` statických `/arch:AVX512`/`-march=` príznakoch v `build.ninja`, bezpečné na AVX2 CPU `i7-12700H`).
- ✅ Reálny 24 Mpx (`6000×4000`, `Q=99`, `libjpeg-turbo`) benchmark na kópiách `temp/python konverzia Audi A7 82*.png` potvrdil dramatické zmenšenie Gain Map vrstvy bez straty vizuálnej HDR vernosti:
  - Ultra HDR JPEG (`_HDR-GM-SF.jpg`): **`14,66 MB` → `6,19 MB`** (`5,81 MB` SDR základ + **`0,38 MB`** Gain Mapa oproti predošlým `8,85 MB` — **23,3× menšia Gain Mapa**, `-57,8 %` celkovo, `iso_app2=2`).
  - HEIC Gain Map (`_HDR-GM-SF.heic`): **`11,35 MB` → `9,24 MB`** (`8,23 MB` SDR základ + **`1,01 MB`** Gain Mapa).
  - AVIF Gain Map (`_HDR-GM-SF.avif`): **`4,80 MB`** (`4,71 MB` SDR základ + **`0,09 MB`** Gain Mapa); SDR AVIF čisté `colr(nclx)` (`nclx=1, prof=0`).
  - JXL Gain Map (`_HDR-GM-SF.jxl`): **`4,66 MB`** (`4,58 MB` SDR základ + **`0,08 MB`** Gain Mapa).

**Postup overenia:**
- `vcpkg install --triplet=x64-windows-portable` + `dumpbin /SYMBOLS` na natívnych `.lib` knižniciach
- `pwsh -File .\scripts\build-all.ps1 -Publish`
- `dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe --version`, `--help` a 24 Mpx `Q=99` CLI beh (`--cli --sdr-suffix --overwrite`) na dočasných kópiách v `%TEMP%\truehdr_v510_verify\`

**Overené:**
- Hybridný `vcpkg install` (`clang-cl 23.1.7` + `MSVC 14.44`): **PASS** (exit 0) + `dumpbin /SYMBOLS` overený na `jxl.lib`, `jpegli.lib`, `hwy.lib`, `openjph.0.32.lib`, `aom.lib`, `x265-static.lib`, `dav1d.lib`, `jpeg.lib`.
- `pwsh -File .\scripts\build-all.ps1 -Publish`: **PASS** (exit 0): `TrueHDRCore.dll` (`1.1.0`, `30,33 MB`, `clang-cl 23.1.7` + `lld-link`), `truehdr_core_test.exe` **ALL C++23 TRUEHDRCORE CODEC CHECKS PASSED** (`Caps: 0x3ff`, `SDR AVIF nclx=1 prof=0`, `Q=95 gm=320x320`, `Q=100 gm=640x640`, `HLG/P3-PQ/P3-SDR` E2E OK), `.NET 10` WinUI 3 Release x64 build **0 Warning(s), 0 Error(s)**, `xUnit` **32/32 PASSED** (`3,26 s`), publikácia `dist/TrueHDRPhotoConverter/` (**141 súborov, 113,27 MB**, `FileVersion=5.1.0.0`, `ProductVersion=5.1.0`) a ZIP `dist/TrueHDRPhotoConverter-v5.1.0-win-x64.zip` (**40,87 MB**).
- Publikované CLI: `--version` (exit 0, `v5.1.0 | TrueHDRCore 1.1.0`), `--help` (exit 0, obsahuje `--sdr-suffix|--no-sdr-suffix` aj `--jpeg-encoder`), 24 Mpx `Q=99` CLI benchmark: **8/8 succeeded (0 recovered, 0 failed) za 142,57 s**, `AudiA7 1_SDR.avif` (`nclx=1 prof=0`), `AudiA7 1_HDR-GM-SF.jpg` (`iso_app2=2`, `6,19 MB`), dočasný priečinok po teste zmazaný.

---

## [2026-12-14] — Voliteľný JPEG enkodér (`libjpeg-turbo` / `jpegli`) v C++23 jadre, GUI, CLI, konfigurácii a návodoch

**Súbory zmenené:**
- `native/vcpkg-overlays/jpegli/{vcpkg.json,portfile.cmake,CMakeLists.txt}`, `native/vcpkg.json` – Pridaný vlastný `vcpkg` overlay port pre samostatný repozitár `google/jpegli` (commit `c7d342c25d`, keďže od `libjxl 0.13.0` bol `jpegli` oddelený). Kompiluje statickú knižnicu `jpegli.lib` s jeho vlastným `jpegli_*` C API a rovnakým `<jpeglib.h>` (`JPEG_LIB_VERSION=62`) ABI ako `libjpeg-turbo` (nulová kolízia symbolov), linkovanú na `highway` s AVX2/AVX3_DL/SSE4 SIMD.
- `native/TrueHDRCore/{CMakeLists.txt,include/truehdr_core.h,src/common.hpp,src/jpeg_encoder.cpp,src/truehdr_api.cpp,tests/core_smoke_test.cpp}` – Pridaný enum `truehdr_jpeg_encoder_t` (`TRUEHDR_JPEG_LIBJPEG_TURBO = 0`, `TRUEHDR_JPEG_JPEGLI = 1`), spätne kompatibilné C ABI funkcie `truehdr_encode_sdr_jpeg_ex` a `truehdr_encode_hdr_gm_jpeg_ex`, rozšírený bitmask schopností (`0x3FF`, bit 9 = `JPEGLI`) a podpora `jpegli` (strict 8-bit `4:2:0` sRGB `SOF0` Baseline, `jpegli_set_progressive_level(0)`, `optimize_coding = TRUE`, 2-DQT `jpegli_set_quality`, zachované ICC/EXIF/XMP) pre SDR JPEG aj obe vrstvy Ultra HDR JPEG.
- `src/TrueHDR.Core/{Models/CodecInfo.cs,Models/AppSettings.cs,Services/SettingsStore.cs,Services/NativeCodecBridge.cs,Services/OutOfProcessCodecEngine.cs,Services/ConversionPipeline.cs,Cli/CliRunner.cs}` – Pridaný enum `JpegEncoder`, nastavenie `jpeg_encoder` v `settings_data.cfg` (predvolene `libjpeg-turbo`), prenos cez `[LibraryImport]` aj `--worker-loop` IPC (`jenc`) a CLI prepínač `--jpeg-encoder libjpeg-turbo|jpegli`.
- `src/TrueHDRPhotoConverter/{MainWindow.xaml,MainWindow.xaml.cs,Services/LocalizationService.cs}` – Pridaný `ComboBox` (`libjpeg-turbo` / `jpegli`, predvolený `libjpeg-turbo`) priamo vedľa poľa kvality JPEG s hover mouse-wheel podporou, lokalizovaným tooltipom, položkou `jpegli` v okne *O aplikácii* a rozšíreným návodom výberu kodeku v *Pomocníkovi* (EN / SK / CZ).
- `tests/TrueHDR.Core.Tests/{SettingsStoreTests.cs,NativeInteropPipelineTests.cs}` – Doplnené testy ukladania/načítania `jpeg_encoder` (vrátane fallbacku `libjpeg-turbo` pri staršom konfigu), schopností `0x3FF` a end-to-end konverzie SDR + Ultra HDR JPEG cez `jpegli`.
- `README.md`, `docs/{README-SK,README-CZ,README-USER,README-USER-SK,README-USER-CZ,SPEC,TECH-STACK,README-DEVELOPER,README-AI-AGENT,CHANGELOG}.md` – Doplnený praktický návod výberu kodeku a JPEG enkodéra (`libjpeg-turbo` vs `jpegli` – banding na hladkých prechodoch vs menšie súbory na textúrovaných scénach) a aktualizovaný tech stack.

**Detaily:**
- ✅ Overený bezkolízny statický build `jpegli.lib` + `jpeg.lib` s rovnakým `JPEG_LIB_VERSION=62` ABI.
- ✅ Porovnávací benchmark na 24 Mpx SDR PNG (`temp/jpegli-vs-libjpeg-turbo/`, Q90/95/98/99) potvrdil porovnateľnú rýchlosť (`~0–25 %`) a o `22–31 %` menšie súbory `jpegli`, no vizuálne silnejší banding na hladkých prechodoch; preto ostáva predvoleným enkodérom `libjpeg-turbo` s voliteľným prepnutím na `jpegli` podľa typu fotky.

**Postup overenia:**
- `vcpkg install --triplet=x64-windows-portable ...` (49/49 balíkov vrátane `jpegli`)
- `pwsh -File .\scripts\build-all.ps1`
- `TrueHDRPhotoConverter.exe --version` a `--help`

**Overené:**
- `vcpkg install`: **49/49 PASS** (vrátane `jpegli:x64-windows-portable@2026-11-18`)
- `scripts/build-all.ps1 -Publish`: `TrueHDRCore.dll` **PASS**, `truehdr_core_test.exe` **ALL C++23 TRUEHDRCORE CODEC CHECKS PASSED** (`Caps: 0x3ff`, `sdr_jpegli.jpg` `sof0=1 sof2=0`, `hdr_gm_jpegli.jpg` `ISO_APP2_total=2`), `.NET 10` WinUI 3 build **0 Warning(s), 0 Error(s)**, `xUnit` **19/19 PASSED**, publikácia `dist/TrueHDRPhotoConverter/` (141 súborov, 113,03 MB) a ZIP `dist/TrueHDRPhotoConverter-v5.0.0-win-x64.zip` (41,72 MB) + overenie `--version`/`--help` na publikovanom EXE.

---

## [2026-12-04] — Statická webstránka (`web/`) a GitHub Actions nasadenie na GitHub Pages + automatický Release ZIP

**Súbory zmenené:**
- `.github/workflows/pages.yml` – Pridaný oficiálny dvojfázový (`build` → `deploy`) GitHub Actions workflow na Node 24 (`actions/checkout@v5`, `configure-pages@v6`, `upload-pages-artifact@v5`, `deploy-pages@v5`), ktorý pri zmene vo `web/` (alebo manuálne cez `workflow_dispatch`) nasadí statický obsah priečinka `web/` na GitHub Pages bez znečistenia rootu repozitára ani `docs/`.
- `web/{index.html,styles.css,app.js,version.json,.nojekyll}`, `web/assets/{favicon.svg,screenshot-en-dark.png,screenshot-en-light.png,screenshot-sk-dark.png,screenshot-sk-light.png,screenshot-cs-dark.png,screenshot-cs-light.png}`, `scripts/capture-web-screenshots.ps1` – Vytvorená moderná responzívna statická stránka v štýle **Windows 11 Fluent 2** s azúrovo-ružovým gradientom `True HDR & SDR` na 1. riadku a jednoliatym 2. riadkom (`Photo Batch Converter` / `Dávkový konvertor fotografií`), jednoikonovým prepínaním **Tmavej/Svetlej témy** (čisté CSS bez SVG `hidden` bugu), fixným GPU-kompozitovaným navbarom bez trasenia pri scrollovaní (nahradené `background-attachment: fixed` za `body::before`), živou lokalizáciou **EN / SK / CZ** s automatickým prepínaním 6 reálnych WinUI 3 screenshotov podľa jazyka aj témy (`screenshot-{lang}-{theme}.png`), maticou natívnych kodekov, schémou prípon, čistým footerom bez verzie a jednotným `web/version.json` kompatibilným s `UpdateChecker.cs`. Pridaný pomocný skript `scripts/capture-web-screenshots.ps1` na opakovateľné zachytenie reálnych WinUI 3 screenshotov.
- `scripts/build-all.ps1` – Pridané automatické balenie prenosného release archívu `dist/TrueHDRPhotoConverter-v<verzia>-win-x64.zip` (`41,64 MB`) po dokončení `-Publish`.
- `README.md`, `AGENTS.md`, `docs/{README-DEVELOPER,README-AI-AGENT,CHANGELOG}.md` – Doplnená dokumentácia pre `web/` a `.github/workflows/pages.yml`.

**Postup overenia:**
- Vizuálna kontrola všetkých 6 zachytených reálnych WinUI 3 screenshotov (`screenshot-{en,sk,cs}-{dark,light}.png` — čistý Windows 11 MicaAlt layout bez osobných ciest) a statická kontrola syntaxe súborov `.github/workflows/pages.yml`, `web/version.json`, `web/index.html`, `web/styles.css`, `web/app.js` a `web/assets/favicon.svg`.

---

## [2026-12-04] — Verzia `5.0.0`: Jednotná natívna Windows 11 architektúra v roote, odstránenie Python verzie, detekcia PNG HDR metadát a 2×2 dashboard

**Súbory zmenené:**
- `python/` *(zmazané)*, `csharp/*` → root (`native/`, `src/`, `tests/`, `scripts/`, `dist/`, `TrueHDRPhotoConverter.slnx`) – Úplne odstránená zastaraná Python (`PySide6`) edícia (po overení neexistencie natívneho HEIC `tmap` a JXL `jhgm` Gain Map zápisu v `pillow-heif`, `imagecodecs`, `heif-enc` a `cjxl`) a celý C# / WinUI 3 / C++23 projekt presunutý priamo do rootu repozitára.
- `src/TrueHDR.Core/{TrueHDR.Core.csproj,Services/UpdateChecker.cs}`, `src/TrueHDRPhotoConverter/TrueHDRPhotoConverter.csproj` – Zvýšená verzia aplikácie na **`5.0.0`** (`FileVersion = 5.0.0.0`).
- `scripts/{bootstrap-tools,use-tools-env,build-all}.ps1`, `.gitignore` – Aktualizované cesty na root štruktúru (`native/`, `src/`, `tests/`, `dist/`) a odstránené Python/PyInstaller záznamy.
- `.vscode/mcp.json`, `.agents/plugins/project-mcp/mcp_config.json`, `.agents/rules/clean-architecture.md`, `.github/instructions/clean-architecture.instructions.md`, `AGENTS.md` – Odstránené Python-only MCP servery (`pyside6`, `ffmpeg-skill`), nahradené Qt/PySide6 pravidlá natívnymi WinUI 3 / `.NET 10` ekvivalentmi a zjednotený agentický kontext.
- `src/TrueHDR.Core/Services/{PngMetadataInspector,FileClassifier,BatchProcessor,ConversionPipeline,OutOfProcessCodecEngine,FileRenamer,SettingsStore}.cs`, `src/TrueHDR.Core/Models/{AppSettings,ProcessingModels}.cs`, `src/TrueHDR.Core/Cli/CliRunner.cs` –
  - ✅ Pridaný hlavičkový inšpektor PNG (`PngMetadataInspector`: priorita `cICP` PQ/HLG → ICC `cicp` → `cLLI`/`mDCV` → názov `iCCP` → `sRGB` → fallback `_HDR` v názve) pri zachovaní triedenia Color / B&W (`_BW`).
  - ✅ Opravený UTF-8 BOM bug (`0xEF 0xBB 0xBF`) v `OutOfProcessCodecEngine` (`UTF8Encoding(false)`), čím zmizol falošný 2. pokus pri prvom enkodovanom súbore.
  - ✅ Pridané lokalizovateľné fázy (`ProgressStage`) a 1-based sledovanie aktuálneho výstupu (`[x/y | a/b] Spracovávam ...: zdroj.png | výstup.ext`) popri presnom progress bare hotových výstupov.
  - ✅ Rozšírené počiatočné počítadlo (`StartCounter`) na 64-bit `long` (`0` až `999 999 999 999`).
- `src/TrueHDRPhotoConverter/{MainWindow.xaml,MainWindow.xaml.cs,Services/LocalizationService.cs,Views/SummaryDialog.cs}` –
  - ✅ Kompaktný 2×2 dashboard (`Nastavenia | Názov`, `Kodeky a kvalita | SDR/HDR výstup`) bez nadpisov 2. úrovne a jedno dynamické tlačidlo v sekcii `Spracovanie` (modré `Spracovať obrázky` → červené `Zastaviť` s Áno/Nie potvrdením rovnakej farby tlačidiel).
  - ✅ Automatické DPI-aware prispôsobenie výšky okna podľa obsahu hlavnej karty na obrazovkách `≥ 1080p` (`~824 px` pri 100 % mierke) a automatická maximalizácia pod `1080p` (minimum `1280×720`).
  - ✅ Opravené zaoblenie aj uzamknutá šírka `SummaryDialog` (bez zúženia tlačidla `Otvoriť výstup` pri kliknutí), odstránená ikonka z title baru, doplnený odkaz `Web` (`https://adambudac.github.io/TrueHDR-Photo-Converter/`) a `GitHub` zarovnaný na `220 px` stĺpec v `O aplikácii`.
- `README.md`, `docs/{README-SK,README-CZ,README-USER,README-USER-SK,README-USER-CZ,README-DEVELOPER,README-AI-AGENT,SPEC,TECH-STACK,IMPLEMENTATION_PLAN,RESEARCH,CHANGELOG}.md` – Kompletná aktualizácia celej dokumentácie na `v5.0.0` (bez zásahu do súkromného `docs/TODO.md`).

**Postup overenia:**
- `pwsh -NoProfile -File .\scripts\build-all.ps1 -Publish`
- Kontrola `VersionInfo` publikovaného `dist\TrueHDRPhotoConverter\TrueHDRPhotoConverter.exe` a prítomnosti `TrueHDRCore.dll`
- Overenie detekcie PNG metadát na `D:\Temp` (17 HDRFrame screenshotov) a `temp\` (Lightroom SDR+HDR pár)

**Overené:**
- `scripts\build-all.ps1 -Publish`: CMake/Ninja C++23 build `TrueHDRCore.dll` **PASS**, natívny test `truehdr_core_test.exe` **PASS**, `.NET 10` WinUI 3 build **0 Warning(s), 0 Error(s)**, `xUnit` **19/19 PASSED**, publikácia do `dist\TrueHDRPhotoConverter\` **úspešná**.
- Publikovaný binárny súbor: `FileVersion = 5.0.0.0`, `ProductVersion = 5.0.0`, `TrueHDRCore.dll` prítomný v `dist\TrueHDRPhotoConverter\`.
- Detekcia PNG metadát: `D:\Temp` → `17 PNG (0 SDR · 17 HDR)`, `temp\` → `2 PNG (1 SDR · 1 HDR)`.
- **Zoštíhlenie `dist\TrueHDRPhotoConverter\`:** Nahradený metapackage `Microsoft.WindowsAppSDK` modulárnymi balíkmi (`WinUI`, `DWrite`, `Runtime` — odstránené nepoužívané `AI`, `ML`/`onnxruntime`/`DirectML`, `Search`, `Widgets` ~55 MB), zapnutý `.NET 10` trimming (`PublishTrimmed=true`, `TrimMode=partial`, `DebuggerSupport=false`, source-generated `JsonSerializerContext` v `OutOfProcessCodecEngine` a `SettingsStore`), prepísaný `NativeFolderPicker.cs` na priame COM vtable volania bez `IL2050` varovania a pridané automatické čistenie nepoužitých jazykových `.mui` priečinkov a `.pdb` v `scripts/build-all.ps1`. Výsledok: `dist/` klesol z **`264,05 MB` (`522` súborov)** na **`112,84 MB` (`141` súborov)** (`43,21 MB` v ZIPe), runtime overené spustením GUI (`HWND` vytvorený, čisté zatvorenie) aj `--worker-loop` IPC enkódovaním.
- Kontrolný grep naprieč aktívnymi skriptami, MCP, pravidlami a dokumentáciou potvrdil 0 zastaraných `csharp/` / `python/` / `pyside6` / `pyinstaller` odkazov.

---

## [2026-12-03] — Verzia `4.1.0` (`python/` + `csharp/`), Wintoys 3-vrstvový kontajner hlavného okna, Home ikona a oprava slovenského preklepu

**Súbory zmenené:**
- `csharp/src/TrueHDR.Core/{TrueHDR.Core.csproj,Services/UpdateChecker.cs,Cli/CliRunner.cs}`, `csharp/src/TrueHDRPhotoConverter/TrueHDRPhotoConverter.csproj`, `python/src/{__init__,models,cli,main}.py` – Zjednotená verzia aplikácie na **`4.1.0`** pre `csharp/` aj `python/` vrátane `--version` v oboch CLI a rozlíšenia stavu `NewerThanPublished` v `UpdateChecker` (ak je lokálna verzia novšia než posledný GitHub release).
- `csharp/src/TrueHDR.Core/Services/{OutOfProcessCodecEngine,BatchProcessor,ConversionPipeline}.cs`, `csharp/src/TrueHDRPhotoConverter/{Program.cs,MainWindow.xaml.cs}` – Okamžité zrušenie spracovania tlačidlom **Zastaviť** (< 50 ms) pomocou izolovaného skrytého worker procesu (`TrueHDRPhotoConverter.exe --worker-loop --parent-pid <pid>`), ktorý sa pri zrušení okamžite ukončí aj uprostred enkódovania (`x265`/`libaom`/`libjxl`/`OpenEXR`) a ihneď zmaže nedokončený `Tempfile_*` bez zanechania polovičných súborov.
- `csharp/src/TrueHDRPhotoConverter/{MainWindow.xaml,MainWindow.xaml.cs,Views/SummaryDialog.cs}` – Pridaná nadradená zaoblená vrstva hlavného obsahu v štýle Wintoys (`LayerFillColorDefaultBrush`, `CornerRadius="8,0,0,0"` nad `MicaAlt` a pod kartami), zúžený a vycentrovaný 48 px bočný panel s aktívnym podfarbením tlačidla, vrchná ikona **Domov** (`&#xE80F;`), automatický `FileSystemWatcher` (250 ms debounce, 0 % záťaž v pokoji) + ikonové tlačidlo **Obnoviť** (`&#xE72C;`), ľudsky čitateľný formát času (hodiny/minúty/sekundy so skloňovaním SK/CZ/EN) a širší `SummaryDialog` s 3 rovnako širokými tlačidlami (`Otvoriť výstup`, `Otvoriť logy`, `Zavrieť`).
- `csharp/src/TrueHDRPhotoConverter/Services/LocalizationService.cs`, `docs/{README-SK,IMPLEMENTATION_PLAN,CHANGELOG}.md` – Oprava slovenského preklepu `jednoprůchodový/ú` → `jednoprechodový/ú`.

---

## [2026-12-03] — Zjednodušenie vstupov len na PNG (odstránené hľadanie EXR / HDR JPEG), sprehľadnenie sekcie Nastavenia (`Súbory` / `Názov`), nové nadpisy a jednoznačný náhľad

**Súbory zmenené:**
- `csharp/src/TrueHDR.Core/Services/{FileClassifier,BatchProcessor,ConversionPipeline,NativeCodecBridge}.cs` – Odstránené zastarané hľadanie a kopírovanie vstupných `.exr` a HDR `.jpg/.jpeg` súborov (aplikácia teraz vyhľadáva výhradne `.png` obrázky; výstup `EXR (HDR only)` z HDR PNG ostáva zachovaný). Opravená podmienka plánovania `BatchProcessor` aj pre samostatný režim `HDR/GainMap (HDR First)`.
- `csharp/src/TrueHDRPhotoConverter/{MainWindow.xaml,MainWindow.xaml.cs,Services/LocalizationService.cs}` –
  - Sekcia `Nastavenia` rozdelená podnadpismi **`Súbory`** (riadok 1: `Načítať` / `Uložiť nastavenia`, riadok 2: `Vybrať priečinok` / `Otvoriť výstup`, riadok 3: cesta, riadok 4: počet nájdených PNG súborov) a **`Názov`** (riadky premenovania + jeden čistý náhľad v tvare `Náhľad: Pokus 1.ext`).
  - Premenované nadpisy a štítky (EN / SK / CZ): **`Kodeky a kvalita`**, **`SDR/HDR výstup`**, **`HDR/GainMap (SDR First)`** a **`HDR/GainMap (HDR First)`**.
- `csharp/tests/TrueHDR.Core.Tests/`, `docs/SPEC.md` – Aktualizované testy (`IsSupportedInput_AcceptsPngOnly`, `HDR-First ONLY` test) a špecifikácia.

---

## [2026-12-03] — Opravy WinUI 3 layoutu (bez posúvania UI), hover wheel bez fokusu, regex validácia polí, odznačenie po kliknutí mimo, presný zerofill a 100 % živá lokalizácia

**Súbory zmenené:**
- `csharp/src/TrueHDR.Core/Services/FileRenamer.cs`, `Models/AppSettings.cs`, `Models/CodecInfo.cs` – Opravený výpočet `Auto` zerofill na presnú zhodu s Pythonom (`1` cifra pre 1–9 fotiek, `2` cifry pre 10–99, `3` pre 100+; predvolené `ZeroFillDigits = 1`) a opravené popisky EXR kompresií (`LJ2K (Lossy HTJ2K)`, `PXR24 (Lossless 16-bit)`).
- `csharp/src/TrueHDRPhotoConverter/MainWindow.xaml`, `MainWindow.xaml.cs`, `Services/LocalizationService.cs`, `Views/SummaryDialog.cs` –
  - Opravené zlé centrovanie, orezávanie vpravo aj posúvanie UI pri zmene jazyka/prefixu (`HorizontalScrollMode="Disabled"`, `HorizontalScrollBarVisibility="Disabled"` na všetkých `ScrollViewer`och).
  - Nahradené `NumberBox` (bez šípok vedľa polí) čistými číselnými `TextBox`mi s regex filtrom (`BeforeTextChanging`: iba povolené cifry a legálne znaky názvov súborov), automatickým orezaním rozsahu na `LostFocus` a **scrollovaním kolieskom myši pri hoveri bez kliknutia/fokusu** na všetkých číselných poliach aj `ComboBox`och (rovnako ako v Pythone).
  - Kliknutie mimo vstupného poľa (alebo `Enter`) okamžite zruší fokus aktívneho poľa.
  - Širšie `ComboBox`y (`310 px`) bez orezávania textu (`Automaticky (predvolený systémom)` / `Automaticky (predvolená systémom)`), vyčistená karta **O aplikácii** (knižnice výhradne pod sebou bez duplicitného jednoriadkového výpisu) a 100 % živý preklad aj pre stavovú lištu, výsledok aktualizácií, EXR kompresie a popis knižníc.
- `csharp/tests/TrueHDR.Core.Tests/` – Rozšírené unit testy pre presný `Auto`/`Manual` zerofill (17/17 prešlo).

---

## [2026-12-03] — Nové suffixy `_HDR-GM-SF` / `_HDR-GM-HF`, oprava Browse, redesign WinUI 3 GUI (bočné menu, témy, EN/SK/CZ preklady, `settings_app.ini` + `settings_data.cfg`)

**Súbory zmenené:**
- `csharp/src/TrueHDR.Core/Models/AppSettings.cs`, `csharp/src/TrueHDR.Core/Services/{ConversionPipeline,SettingsStore,UpdateChecker}.cs`, `csharp/src/TrueHDR.Core/Cli/CliRunner.cs` – Nové oddelené výstupné prípony `_HDR-GM-SF` (SDR-first: JPEG, AVIF, HEIC, JXL) a `_HDR-GM-HF` (Adobe HDR-first: AVIF, HEIC, JXL) s možnosťou spustiť oba režimy naraz bez kolízie názvov; rozdelenie konfigurácie na `settings_app.ini` (jazyk + téma) a `settings_data.cfg` (konfigurácia konvertora s migráciou zo staršieho `settings.json`); pridaný `UpdateChecker` pre GitHub Releases / budúci statický `version.json`.
- `python/src/converter.py`, `python/tests/{unit_tests,integration_test}.py` – Zosúladenie SDR-first Gain Map výstupov na `_HDR-GM-SF` (50/50 pytest prešlo).
- `csharp/src/TrueHDRPhotoConverter/Services/{NativeFolderPicker,LocalizationService}.cs`, `MainWindow.xaml/.cs`, `Views/SummaryDialog.cs` – Oprava pádu po kliknutí na Browse (natívny Win32 COM `IFileDialog` `FOS_PICKFOLDERS`), odstránenie horného zeleného InfoBaru aj badge vedľa názvu aplikácie, minimálna veľkosť okna `1280×720`, vertikálne usporiadanie sekcií zhodné s Pythonom bez rušivých podtextov, kompaktné ikonové bočné menu (Segoe Fluent Icons: Konvertor, Aktualizácie, Pomocník, O aplikácii, Nastavenia), prepínanie svetlej/tmavej témy (v štýle Wintoys) a okamžitá lokalizácia **EN / SK / CZ** bez reštartu a bez straty rozpracovaných hodnôt.
- `csharp/tests/TrueHDR.Core.Tests/` – Aktualizované a rozšírené xUnit testy (17/17 prešlo vrátane 15-výstupového end-to-end testu SDR + HDR-PQ + HDR-GM-SF + HDR-GM-HF + EXR).
- `AGENTS.md`, `README.md`, `docs/*.md`, `docs/TODO.md` – Synchronizácia dokumentácie a doplnená poznámka pre budúcu statickú GitHub stránku aktualizácií do `docs/TODO.md` na výslovnú žiadosť používateľa.

---

## [2026-12-03] — Natívna Windows 11 edícia (`.NET 10` + `WinUI 3` + `C++23 TrueHDRCore.dll`), side-by-side `python/` + `csharp/`, HEIC `tmap` & JXL `jhgm` Gain Map, Adobe `HDR-first` a opravy všetkých auditovaných chýb kodekov

**Súbory a štruktúra zmenené:**
- `python/` – Presunutá celá pôvodná PySide6 edícia (`src/`, `tests/`, `tools/`, `bin/`, `requirements.txt`, `pytest.ini`) do priečinka `python/` pre paralelnú (side-by-side) údržbu.
- `python/src/python_encoders.py`, `python/src/converter.py`, `python/tests/unit_tests.py` – Backport všetkých kritických auditovaných opráv kodekov:
  - **Ultra HDR JPEG:** Jednoprechodový ISO 21496-1 Gain Map výpočet v NumPy s normovým `offset = 1/64`, skutočným peak headroomom fotky (`max(205, peak) / 203` namiesto stropu `49,26`), striktným `4:2:0` základom aj Gain Mapou (548 B Rec.2020 alternate ICC), bez dvojitého stratového enkódovania a bez duplicitného APP2 markera.
  - **HEIC SDR & HDR-PQ:** Zapnuté `SAVE_NCLX_PROFILE = True`, `512×512` grid tiling (`GRID_TILE_SIZE = 512`), `full_range_flag = 0` pri 10-bit PQ a odstránenie konfliktného PNG ICC profilu pre spoľahlivý zápis `colr(nclx)` (`1/13/1` a `9/16/9`) bez BT.601 oranžového posunu.
  - **AVIF HDR-PQ & GainMap:** Odstránený konfliktný PNG ICC pri 10-bit PQ AVIF (čistý CICP `9/16/9`) a opravený `auto_sdr` `--cicp-base` z `12/13/1` na `1/13/1`.
- `csharp/scripts/{bootstrap-tools,use-tools-env,build-all}.ps1`, `.gitignore` – 100 % lokálny vývojársky toolchain v `.tools/` (`.NET 10 SDK 10.0.404`, prenosný `MSVC 14.44.35207` + `Windows 11 SDK 10.0.26100.0`, `CMake 4.5.1`, `Ninja 1.13.2`, `NASM 2.16.03`, `vcpkg 2026-11-30`, lokálna NuGet cache `.tools/nuget/`) bez globálnej inštalácie Visual Studia.
- `csharp/native/` (`TrueHDRCore/`, `triplets/x64-windows-portable.cmake`, `vcpkg.json`, `vcpkg-overlays/{x265,libheif}/`) – Nová natívna `C++23` knižnica `TrueHDRCore.dll` kompilovaná priamo z oficiálnych C/C++ knižníc (`libpng 1.6.59`, `libjpeg-turbo 3.2.1`, `libultrahdr 2.0.2`, `libavif 1.4.2`/`aom 3.15.3`/`dav1d 1.5.5`, multi-bit-depth 8+10-bit AVX2 `x265 4.3`, `libheif 1.23.7` s `tmap` + čistým GPU HW-dekódovateľným HEVC `Main`/`Main 10` `profile_idc=1/2`, `libjxl 0.13.0` s ISO 21496-1 `jhgm` boxom, `OpenEXR 3.5.5` s HTJ2K, `lcms2 2.19.1`) bez FFmpeg a bez externých CLI nástrojov; striktné `4:2:0` pre všetky základné fotky aj 3-kanálové Gain Mapy a voliteľný prepínač Adobe `HDR-first` pre AVIF, HEIC `tmap` a JXL `jhgm`.
- `csharp/src/TrueHDR.Core/`, `csharp/src/TrueHDRPhotoConverter/`, `csharp/tests/TrueHDR.Core.Tests/` – Nová headless `.NET 10` doménová vrstva (`[LibraryImport]` C ABI bridge, klasifikátor, renamer, pipeline, CLI) + Windows 11 **WinUI 3** (`Microsoft.WindowsAppSDK 2.7.0`, Mica backdrop) GUI aplikácia a 16 xUnit testov vrátane kompletného end-to-end native interop testu.
- `AGENTS.md`, `README.md`, `docs/*.md` – Kompletná synchronizácia living dokumentácie (EN/SK/CZ), špecifikácie, tech stacku, plánu a výskumu.

---

## [2026-11-23] — Premenovanie projektu na TrueHDR Photo Converter

**Súbory zmenené:**
- `src/gui.py`, `src/cli.py`, `src/config.py`, `tools/build_exe.py` – Zjednotenie názvu aplikácie na **TrueHDR Photo Converter** (titulok GUI okna), CLI `prog="TrueHDRPhotoConverter"`, `%APPDATA%/TrueHDRPhotoConverter/` a názvy release artefaktov `dist/TrueHDRPhotoConverter.exe` + `dist/TrueHDRPhotoConverter.zip`.
- `AGENTS.md`, `README.md`, `docs/*.md` – Aktualizácia všetkých názvov a referencií naprieč EN/SK/CZ dokumentáciou.

---

## [2026-11-23] — Odstránenie OpenCV (−112 MiB), upgrade balíkov a čistý portable ZIP

**Súbory zmenené:**
- `src/python_encoders.py`, `src/exr_encoder.py`, `tests/unit_tests.py`, `tests/test_retry_processing.py` – Úplne odstránená závislosť na `opencv-python` (`111,76 MiB` v builde); 8-bit aj 16-bit PNG sa dekódujú priamo cez `imagecodecs.png_decode` (`libpng 1.6.59`).
- `requirements.txt` – Aktualizované a zjednotené verzie: `PySide6==6.12.0`, `pytest==9.2.0`, `pytest-qt==4.5.0`, `pyinstaller==6.22.3`, `imagecodecs==2026.11.11`, `pillow==13.0.0`, `pillow-heif==1.8.1`, `OpenEXR==3.5.5`, `numpy==2.5.5` (bez `opencv-python`).
- `src/config.py`, `tools/build_exe.py` – Automatická detekcia prenosného režimu pri `--onedir` (`_internal/` vedľa EXE), takže do ZIPu netreba pribaliť `data/settings.json` (vytvorí sa automaticky z predvolených hodnôt); pridané `imagecodecs._png` do `HIDDEN_IMPORTS`, `--exclude-module cv2`, a automatické zmazanie rozbaleného `dist/TrueHDRConverter/` po vytvorení `dist/TrueHDRConverter.zip`.
- `AGENTS.md`, `docs/TECH-STACK.md`, `docs/README-DEVELOPER.md`, `docs/README-AI-AGENT.md` – Synchronizácia dokumentácie.

---

## [2026-11-23] — Prenosný `--onedir` + ZIP build, kompletná dokumentácia a príprava na publikovanie

**Súbory zmenené:**
- `tools/build_exe.py`, `src/config.py` – Rozšírený build skript o tvorbu oboch GitHub Release artefaktov jedným príkazom: samostatný `dist/TrueHDRConverter.exe` (`--onefile`) aj prenosný `dist/TrueHDRConverter/` (s priamym `bin/` a predvyplneným `data/settings.json` pre portable režim vrátane `data/logs/`) zabalený do `dist/TrueHDRConverter.zip`.
- `.gitignore`, `.gitattributes` – Doplnené ignorovanie Python/pytest/PyInstaller/build/`bin/`/`data/`/`logs/` artefaktov a explicitné `binary`/EOL pravidlá pre obrázky, EXE/DLL/ZIP a skripty.
- `AGENTS.md`, `README.md`, `docs/README-SK.md`, `docs/README-CZ.md`, `docs/README-USER.md`, `docs/README-USER-SK.md`, `docs/README-USER-CZ.md`, `docs/README-DEVELOPER.md`, `docs/README-AI-AGENT.md`, `docs/IMPLEMENTATION_PLAN.md` – Kompletná aktualizácia všetkých dokumentačných a jazykových mutácií (EN/SK/CZ) bez šablónových placeholderov.

---

## [2026-11-23] — Priečinok `bin/` (`avifgainmaputil` + `cjxl`) a self-contained PyInstaller `--onefile` build

**Súbory zmenené:**
- `bin/`, `.gitignore` – Vytvorený priečinok `bin/` (18,06 MiB, pridaný do `.gitignore`) s minimálnymi binárkami `avifgainmaputil.exe` (`12,36 MiB`, standalone) a `cjxl.exe` + jeho DLL knižnice (`5,70 MiB`).
- `src/models.py`, `src/converter.py`, `src/python_encoders.py` – Prepnutie JPEG XL na pribalený `cjxl` pre maximálnu kompresiu (`--gaborish 1 --brotli_effort 11 --modular 0`), pričom JPEG/UltraHDR JPEG/AVIF/HEIC/EXR ostávajú natívne v Pythone.
- `src/config.py` – `detect_tools()` uprednostňuje pribalený `bin/` (`_MEIPASS/bin` pre `--onefile`, `exe_dir/bin` pre `--onedir`, `root/bin` pre vývoj) na začiatku `PATH`.
- `tools/build_exe.py` – Aktualizovaný PyInstaller `--onefile` build tak, aby automaticky pribalil `bin/` + presné dynamické Cython moduly `imagecodecs`, `pillow_heif` a `OpenEXR` do jedného `dist/TrueHDRConverter.exe`.
- `tests/unit_tests.py`, `tests/test_retry_processing.py`, `docs/SPEC.md`, `docs/TECH-STACK.md` – Synchronizácia testov a dokumentácie.

---

## [2026-11-23] — 4:2:0 Ultra HDR JPEG Scenár 3 a viacvláknový AVIF/JXL v Python enkóderoch

**Súbory zmenené:**
- `src/python_encoders.py`, `src/converter.py` – Upravené `encode_hdr_gm_jpeg` na optimalizovaný 4:2:0 SDR JPEG základ so zachovaním ICC profilu (`jpeg8_encode` → `jpeg8_decode` → `ultrahdr_encode` → `ultrahdr_encode_jpeg`, pokles z `8,10 MiB` na `7,01 MiB`, `yuvj420p`), pridané plné viacvláknové spracovanie `numthreads=os.cpu_count()` pre AVIF aj JXL a `tilelog2=(2, 2)` pre `avif_encode` (~7,5× zrýchlenie AVIF).
- `docs/SPEC.md` – Zosynchronizovaná špecifikácia.

---

## [2026-11-23] — Prechod na natívne Python enkódery (`imagecodecs`, `pillow-heif`, `OpenEXR`)

**Súbory zmenené:**
- `src/python_encoders.py` – Nový natívny modul nahrádzajúci externé binárky (`cjpeg`, `cjxl`, `heif-enc`, `avifenc`, `ffmpeg`, `ultrahdr_app`) knižnicami `imagecodecs 2026.11.11` (`libjpeg-turbo 3.2.1`, `libjxl 0.13.0`, `libavif 1.4.2`/`aom 3.15.3`, `libultrahdr 2.0.2`), `pillow-heif 1.8.1` (`libheif 1.23.6` + `x265 4.3`) a `Pillow 13.0.0` + `numpy 2.5.5`. Každé PNG + ICC profil sa dekóduje do RAM iba raz (Unicode-safe cez `np.fromfile` + `cv2.imdecode`).
- `src/exr_encoder.py` – Pridaná funkcia `encode_hdr_rgb16_to_exr` na priame enkódovanie už načítaného `uint16` poľa z RAM bez opakovaného čítania PNG z disku.
- `src/converter.py`, `src/models.py`, `src/config.py` – Prepnutie celej SDR/HDR pipeline na natívne Python enkódery so zachovaným retry mechanizmom (max. 2 pokusy), čistením parciálnych výstupov, kooperatívnym zrušením a štruktúrovaným logovaním chýb; jediný voliteľný externý CLI nástroj ostáva `avifgainmaputil` pre `_HDR-GM.avif` (pričom aj jeho Scenario 0 fallback bez SDR PNG beží v Pythone bez `ffmpeg` a `ultrahdr_app`).
- `requirements.txt`, `tests/unit_tests.py`, `tests/test_retry_processing.py`, `docs/SPEC.md`, `docs/TECH-STACK.md`, `README.md`, `docs/README-SK.md` – Aktualizované závislosti, reálne binárne round-trip testy a dokumentácia.

---

## [2026-11-23] — EXR (HDR only) nezávislý od checkboxov HDR/PQ a HDR/GainMap

**Súbory zmenené:**
- `src/converter.py`, `src/worker.py` – Odstránené SDR EXR enkódovanie z `convert_sdr`; HDR EXR (`_HDR.exr`, lineárny 16-bit half-float Rec.2020) sa teraz generuje pri zapnutom `EXR (HDR only)` **nezávisle** od checkboxov `HDR/PQ` a `HDR/GainMap` (aj keď sú oba vypnuté).
- `src/gui.py` – Premenovanie checkboxu na **`EXR (HDR only)`** pri zachovaní presného spoločného zarovnania vstupných polí v sekciách `Settings` a `Codecs`.
- `tests/unit_tests.py`, `tests/test_gui_settings_persistence.py` – Overenie preskočenia EXR pre SDR, nezávislého generovania `_HDR.exr` pri vypnutých `HDR/PQ` aj `HDR/GainMap` a presného GUI zarovnania bez prekryvu.
- `docs/SPEC.md`, `README.md`, `docs/README-SK.md` – Synchronizácia dokumentácie.

---

## [2026-11-23] — Zjednotenie HDR HEIC spúšťania s JXL (zatiaľ bez GainMap)

**Súbory zmenené:**
- `src/converter.py` – Presunutie HDR HEIC enkódovania (`_HDR-PQ.heic`) do vetvy `any_hdr_enabled`, takže sa rovnako ako HDR JXL vygeneruje presne raz pri zapnutom aspoň jednom HDR checkboxe (`HDR/PQ` alebo `HDR/GainMap`), bez duplicity a pripravené na budúce rozdelenie na `_HDR-GM.heic` po pridaní `libultrahdr v2.x` / `libheif` `tmap` podpory.
- `tests/unit_tests.py` – Rozšírené overenie jednorazového behu `heif-enc` pri oboch HDR checkboxoch aj pri samotnom `HDR/GainMap`.
- `docs/SPEC.md`, `docs/RESEARCH.md`, `README.md`, `docs/README-SK.md` – Zosynchronizovaná dokumentácia pre HDR HEIC a budúci GainMap split.

---

## [2026-11-23] — Oprava SDR HEIC enkódovania pre libheif 1.23.4+

**Súbory zmenené:**
- `src/converter.py` – Odstránený flag `--bit-depth 8` z príkazu `heif-enc` v `convert_sdr`: `libheif 1.23.4` natívne enkóduje 8-bit PNG ako 8-bit HEIC a explicitné `--bit-depth 8` odmieta chybou (`exit code 5: Bit depth for input HDR images must be 9-16 bits.`).
- `tests/unit_tests.py` – Pridaný regresný test overujúci, že SDR `heif-enc` nepoužíva flag `--bit-depth`.
- `docs/SPEC.md` – Aktualizovaná špecifikácia SDR HEIC príkazu.

---

## [2026-11-23] — Zarovnanie Settings ↔ Codecs a checkbox Space after prefix

**Súbory zmenené:**
- `src/models.py`, `src/config.py`, `src/renamer.py`, `src/cli.py` – Pridaná voľba `space_after_prefix` (predvolene `True`, CLI `--no-space-after-prefix`), ktorá vkladá medzeru medzi prefix a počítadlo (napr. `Auto 23`), pokiaľ prefix už nekončí oddeľovačom (` `, `_`, `-`), a rešpektuje `counter_enabled`.
- `src/gui.py` – Pridaný checkbox **`Space after prefix`** priamo pod `Rename` a zjednotená šírka ľavého stĺpca `QGridLayout` medzi sekciami `Settings` a `Codecs`, aby boli všetky vstupné polia v jednej presnej vertikálnej rovine.
- `tests/test_gui_settings_persistence.py`, `tests/unit_tests.py` – Pridané testy pre `space_after_prefix` a geometrické overenie pixelovej roviny medzi `Settings` a `Codecs`.

---

## [2026-11-23] — EXR pre SDR aj HDR, default LJ2K, zoradenie kompresií a zarovnanie GUI

**Súbory zmenené:**
- `src/models.py` – Zmena predvolenej EXR kompresie na **`lj2k`**, preusporiadanie `EXR_COMPRESSIONS` (`none` → lossless od najhoršej po najlepšiu: `rle`, `htj2k32`, `htj2k256`, `pxr24`, `zstd`, `zips`, `zip`, `piz` → lossy od najhoršej po najlepšiu: `b44`, `b44a`, `dwaa`, `dwab`, `lj2k`).
- `src/exr_encoder.py`, `src/converter.py` – Pridaná podpora SDR EXR (`encode_sdr_png_to_exr`: sRGB EOTF LUT → lineárny 16-bit half-float, Rec.709 `chromaticities`, `whiteLuminance = 80.0`) v `convert_sdr`.
- `src/gui.py` – Premenovanie checkboxu na `EXR` (odstránené `(HDR Only)`), prepnutie sekcie `Codecs` na 12-stĺpcový `QGridLayout` pre presné zarovnanie `combo_exr_compression` ku spinboxom.
- `tests/unit_tests.py`, `tests/test_gui_settings_persistence.py` – Overenie defaultu `lj2k`, poradia kompresií, SDR EXR výstupu aj pixelového zarovnania widgetov v `Codecs`.

---

## [2026-11-23] — Natívny Python OpenEXR 3.5.5 enkóder (všetky kompresie + Rec.2020 chromaticities)

**Súbory zmenené:**
- `src/exr_encoder.py` – Nový natívny Python modul využívajúci oficiálny `OpenEXR==3.5.5`, `numpy` a `opencv-python`: rýchly 65536-prvkový SMPTE ST 2084 (PQ) EOTF LUT → lineárny 16-bit half-float (`whiteLuminance = 203.0`), explicitné Rec.2020 `chromaticities`, všetkých 14 OpenEXR kompresií (`piz`, `zip`, `zips`, `dwab`, `dwaa`, `lj2k`, `htj2k256`, `htj2k32`, `zstd`, `b44a`, `b44`, `pxr24`, `rle`, `none`) a funkcia `recompress_exr`.
- `src/models.py`, `src/config.py`, `src/gui.py`, `src/cli.py`, `src/converter.py` – Prepnutie `exr` kodeku z `ffmpeg` + `exrstdattr` na `openexr_python`, pridanie výberu kompresie `exr_compression` do `AppSettings`, GUI (`QComboBox` vedľa `EXR (HDR Only)`) aj CLI (`--exr-compression`).
- `requirements.txt` – Pridané `OpenEXR==3.5.5`, `numpy>=2.0.0`, `opencv-python>=4.10.0`.
- `tests/unit_tests.py`, `tests/test_gui_settings_persistence.py` – Overenie reálneho zápisu EXR hlavičky (`DWAB`, Rec.2020 `chromaticities`, `whiteLuminance = 203.0`) a GUI persistencie `exr_compression`.
- `README.md`, `docs/README-SK.md`, `docs/SPEC.md`, `docs/TECH-STACK.md` – Aktualizácia dokumentácie.

---

## [2026-11-23] — Pridanie EXR (HDR Only) cez FFmpeg a zjednotenie HDR JXL spúšťania

**Súbory zmenené:**
- `src/models.py`, `src/config.py`, `src/cli.py`, `src/gui.py` – Pridaný nový exportný kodek **`EXR (HDR Only)`** (`exr`) do sekcie `Codecs` (vyžaduje `ffmpeg`, bez lossy spinboxu, označený `16-bit half (ZIP16 lossless)`), oddelené `CODECS_WITH_QUALITY` od `ALL_CODECS`.
- `src/converter.py` – Implementované `_encode_hdr_exr` cez `ffmpeg` (`zscale` Rec.2020 PQ → Rec.2020 linear, `-format half -compression zip16`, suffix `_HDR.exr` + voliteľný Rec.2020 `chromaticities` tag cez `exrstdattr` ak je v `PATH`); upravené spúšťanie HDR JXL aj HDR EXR tak, aby sa vygenerovali presne raz pri zapnutom aspoň jednom HDR checkboxe (`HDR/PQ` alebo `HDR/GainMap`), JXL vždy ako `_HDR-PQ.jxl`.
- `tests/unit_tests.py`, `tests/test_gui_settings_persistence.py` – Overenie jednorazového behu JXL a EXR pri oboch HDR checkboxoch aj pri samotnom `HDR/GainMap`.
- `docs/SPEC.md`, `docs/RESEARCH.md`, `README.md`, `docs/README-SK.md` – Zaznamenaný benchmark EXR kompresií (`zip16` 63,30 MiB vs `piz` 64,47 MiB) a poznámka o budúcom rozšírení GainMap pre JXL.

---

## [2026-11-23] — Oddelenie HDR/PQ a HDR/GainMap, nová GUI sekcia a Rec.2020 Ultra HDR JPEG

**Súbory zmenené:**
- `src/models.py`, `src/config.py` – Rozdelenie HDR konfigurácie na `hdr_pq_enabled` a `hdr_gm_enabled` (so spätnou migráciou legacy `hdr_enabled`), detekcia nástrojov `ffmpeg`, `ultrahdr_app` a `avifgainmaputil`.
- `src/gui.py`, `src/cli.py` – Odstránenie starých checkboxov `Process SDR/HDR images` zo sekcie `Settings`, pridanie novej sekcie **`SDR/HDR processing`** pod `Codecs` s voľbami **`SDR`**, **`HDR/PQ`**, **`HDR/GainMap`**; CLI prepínače `--no-hdr-pq` a `--no-hdr-gm`.
- `src/converter.py`, `src/worker.py` – Nové výstupné suffixy **`_HDR-PQ`** a **`_HDR-GM`**, automatické párovanie HDR PNG so SDR PNG rovnakej bázy, implementácia Rec.2020 PQ Ultra HDR JPEG (`ultrahdr_app` Scenario 3 so SDR PNG a Scenario 0 s auto SDR odhadom bez SDR PNG) a ISO 21496-1 AVIF Gain Map (`avifgainmaputil combine`).
- `tests/unit_tests.py`, `tests/integration_test.py`, `tests/test_gui_settings_persistence.py` – Aktualizované a nové testy pre GUI persistenciu, `_HDR-PQ` / `_HDR-GM` suffixy, Scenario 3 aj Scenario 0.
- `README.md`, `docs/README-SK.md`, `docs/SPEC.md`, `docs/TECH-STACK.md`, `docs/RESEARCH.md` – Synchronizácia dokumentácie.

---

## [2026-11-23] — Komplexná oprava kodekov, living dokumentácie a pipeline

**Súbory zmenené:**
- `src/converter.py` – Oprava HDR HEIC transfer characteristic na 16 (PQ), odstránenie deštruktívneho `--ignore-icc`, úprava SDR AVIF CICP na `1/13/1`, explicitné vynútenie VarDCT (`--modular 0`) pre `cjxl`, prečistenie parametrov x265, použitie atomického `replace` pri publikovaní výstupov.
- `src/classifier.py` – Úplné odstránenie rizikového suffixu `-1`/`-2`, striktná podpora suffixov `_BW`, `_HDR`, `_BW_HDR` (SDR Color zostáva čisté bez prípony), zahrnutie EXR a JPG HDR do `unique_bases`.
- `src/worker.py` – Odstránenie pádu workeru pri absencii PNG (spracovanie aj pri prítomnosti samotných EXR / JPG HDR), nahradenie tichej výnimky korektným logovaním varovania.
- `src/config.py` – Rozšírenie povoleného rozsahu zerofill na 1 až 99 číslic, pridanie funkcie `logs_dir()` smerujúcej do `logs/` vo vývoji a `<config_root>/logs/` v release, automatická viditeľnosť štandardných ciest pre `cjxl` a ďalšie nástroje.
- `pytest.ini` – Konfigurácia lokálneho behu testov bez kolízií prístupových práv v `%LOCALAPPDATA%`.
- `tests/unit_tests.py` – Prispôsobenie testov novej schválenej schéme suffixov a pridanie testov pre zerofill do 99 a `logs_dir`.
- `README.md`, `docs/README-SK.md`, `docs/SPEC.md`, `docs/TECH-STACK.md`, `docs/README-DEVELOPER.md`, `docs/README-AI-AGENT.md`, `docs/IMPLEMENTATION_PLAN.md`, `docs/RESEARCH.md` – Kompletne zmigrovaná živá dokumentácia z `.old` súborov do novej šablóny a zmazanie `README.md.old` a `README-SK.md.old`.
- `docs/AUDIT.md` – Vyčistenie vyriešených a overených položiek `AUD-001` až `AUD-010`.

**Vyriešené problémy z auditu:**
- ✅ **AUD-001 (P1):** Opravený `transfer_characteristic` v `heif-enc` z chybnej hodnoty 13 (sRGB) na **16** (SMPTE ST 2084 / PQ).
- ✅ **AUD-002 (P1):** Obnovená a zosúladená living dokumentácia vo všetkých určených jazykoch (EN/SK), zmazané staré `.old` súbory.
- ✅ **AUD-003 (P1):** Odstránený parameter `--ignore-icc` z AVIF konverzií pre plné zachovanie farebných profilov zo zdrojového PNG.
- ✅ **AUD-004 (P1):** Vyčistené nepodporované x265 parametre (`-p quality=...`) a potvrdený 10-bit YUV 4:2:0 formát pre AVIF a HEIC pre maximálnu úsporu dát a hardvérové dekódovanie cez NVENC.
- ✅ **AUD-005 (P2):** Opravený koeficient matice v SDR AVIF z BT.601 (`6`) na BT.709 (`1`) v `--cicp 1/13/1`.
- ✅ **AUD-006 (P2):** Zabezpečený plynulý beh workeru aj pri absencii PNG súborov a zahrnutie EXR/JPG HDR do `unique_bases`.
- ✅ **AUD-007 (P2):** Zrušená falošná detekcia čiernobieleho obrazu pri koncovke `-2`; nastavená striktná schéma bez prípony / `_BW` / `_HDR` / `_BW_HDR`.
- ✅ **AUD-008 (P2):** Vytvorený `pytest.ini` s izolovaným `basetemp` a `cache_dir` v projekte.
- ✅ **AUD-009 (P3):** Zjednotený rozsah zerofill na 1 až 99 číslic v GUI aj v konfiguračnej vrstve.
- ✅ **AUD-010 (P3):** Zavedený `logs_dir()` smerujúci do `logs/` vo vývojovom režime a odstránené tiché potláčanie výnimiek v `_rename_companion_files`.

**Overené:**
- `python -m pytest` – všetkých 42 automatických testov prešlo za 0.28s.
- `ffprobe` na vygenerovanom HEIC z `temp/Audi A7 82_HDR.png` potvrdil `Color transfer: smpte2084`, `Color primaries: bt2020`, `Pix fmt: yuv420p10le`.
- Overené nové verzie externých nástrojov: FFmpeg 9.1, libjxl 0.13.0, libjpeg-turbo 3.2.1, libheif 1.23.4, libavif 1.4.2.
