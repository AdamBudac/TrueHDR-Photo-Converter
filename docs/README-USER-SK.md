# 📖 Používateľská príručka (`README-USER-SK.md`)

[English](./README-USER.md) | **Slovenčina** | [Čeština](./README-USER-CZ.md)

Tento návod je určený pre koncového používateľa aplikácie **TrueHDR Photo Converter (`v5.1.0`)**.

---

## 1. O aplikácii

- Automaticky roztriedi, premenuje a skonvertuje exportované SDR (8-bit sRGB / Display P3 / Adobe RGB) a True HDR (16-bit Rec.2020 PQ / HLG) **PNG** fotografie do moderných formátov: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.
- Najskôr kontroluje **skutočné farebné metadáta PNG** (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV`), automaticky normalizuje nekanonické farebné priestory PNG (Display P3 / Adobe RGB SDR → sRGB; HLG / Display P3 PQ HDR → Rec.2020 PQ) a pri absencii metadát použije fallback podľa prípony `_HDR` — takže automaticky rozpozná exporty z Lightroomu, HDR screenshoty z HDRFrame aj vstupné PNG s príponou alebo bez prípony `_SDR` / `_BW_SDR`.
- Nikdy neprepisuje pôvodné fotky – všetky výsledky bezpečne ukladá do podpriečinka `output/` vo vybranom adresári.

---

## 2. Požiadavky a spustenie

- **Operačný systém:** Windows 11 (odporúčaný) / Windows 10 (64-bit)
- **Ďalšie požiadavky:** Žiadne — prenosný balík (`dist/TrueHDRPhotoConverter/`) je kompletne samostatný (`.NET 10` + WinUI 3 + natívne C++23 jadro `TrueHDRCore.dll`, bez externých CLI nástrojov).
- Spustite priamo **`TrueHDRPhotoConverter.exe`** z priečinka vydania.

---

## 3. Ovládanie a prvé kroky

1. **Nastavenia (ľavá horná karta):**
   - Pomocou **Načítať nastavenia** / **Uložiť nastavenia** načítate alebo uložíte konfiguráciu (`settings_data.cfg`).
   - Kliknite na **Vybrať priečinok s obrázkami** a zvoľte priečinok s PNG fotkami, prípadne **Otvoriť výstup** pre rýchle otvorenie `output/`.
   - Priečinok sa sleduje automaticky (`FileSystemWatcher`) pri pridaní, premenovaní alebo zmazaní PNG súborov; k dispozícii je aj tlačidlo **Obnoviť** vedľa cesty.
2. **Názov (pravá horná karta):**
   - **Premenovať:** Zapne/vypne premenovanie a určí prefix (predvolene `Image`).
   - **Pridať medzeru:** Automaticky vloží medzeru medzi prefix a číslo (napr. `Dovolenka 1`), ak prefix už nekončí medzerou, `_` alebo `-`.
   - **Počítadlo & Doplnenie núl:** Počiatočné číslo (`0`–`999 999 999 999`) a automatické/manuálne doplnenie núl (`1`–`99` číslic) s čistým jednoriadkovým náhľadom (`Dovolenka 1.ext`). Nad číselnými poľami a roletkami stačí pootočiť kolieskom myši bez kliknutia.
3. **Kodeky a kvalita (ľavá spodná karta):**
   - Zaškrtnite želané formáty **JPEG**, **JPEG XL**, **HEIC**, **AVIF** (kvalita `0`–`100`) a **EXR (len HDR)** (všetkých 14 OpenEXR kompresií, predvolená `LJ2K (Stratová HTJ2K)`).
   - Vedľa poľa kvality pre **JPEG** zvoľte JPEG knižnicu (**`libjpeg-turbo`** predvolená alebo **`jpegli`**). Obe vytvárajú štandardný 8-bit `4:2:0` sRGB `SOF0` Baseline JPEG s optimalizovaným Huffmanom a použijú sa pre SDR JPEG aj Ultra HDR JPEG (SDR základ + 4:2:0 Gain Mapa). Výber sa ukladá do `settings_data.cfg`.
4. **SDR/HDR výstup (pravá spodná karta):**
   - **SDR** a **Pridať príponu `_SDR`:** Spracuje bežné 8-bit sRGB SDR PNG fotky. Zaškrtnutím **Pridať príponu `_SDR`** (predvolene vypnuté; `sdr_suffix_enabled` v `settings_data.cfg`, CLI `--sdr-suffix` / `--no-sdr-suffix`) sa doplní `_SDR` na rovnakú pozíciu ako `_HDR` (`Image 1_SDR.jpg`, `Image 1_BW_SDR.jpg`). Funguje so zapnutým aj vypnutým premenovaním a nikdy neduplikuje už existujúcu príponu `_SDR`.
   - **HDR/PQ:** Vytvorí 10-bit/PQ Rec.2020 výstupy (`_HDR-PQ.jxl`, `_HDR-PQ.heic`, `_HDR-PQ.avif`).
   - **HDR/GainMap (SDR First):** Vytvorí mobilne kompatibilné ISO 21496-1 SDR-first Gain Map výstupy (`_HDR-GM-SF.jpg`, `_HDR-GM-SF.jxl`, `_HDR-GM-SF.heic`, `_HDR-GM-SF.avif`) z párového SDR + HDR PNG (alebo automatickým SDR fallbackom). Pre `Q < 100` používa Gain Mapa kompaktné 1/2 lineárne rozlíšenie s adaptívnou kvalitou (`Q−10` pre `Q 80–99`, `70` pre `75–79`, `Q−5` pre `15–74`, `10` pre `10–14`); pri **`Q = 100`** zachováva **plné rozlíšenie 1:1 + `Q = 100`** (v JXL bezstratový Modular).
   - **HDR/GainMap (HDR First):** Vytvorí Adobe HDR-first PQ + Gain Map výstupy (`_HDR-GM-HF.jxl`, `_HDR-GM-HF.heic`, `_HDR-GM-HF.avif`); možno spustiť samostatne aj naraz so `SDR First`.
   - *Poznámka:* `EXR (len HDR)` vytvára lineárny Rec.2020 `_HDR.exr` nezávisle od prepínačov `HDR/PQ` a `HDR/GainMap`.
5. **Spracovanie (spodná karta):**
   - Kliknite na **Spracovať obrázky**. Počas behu sa tlačidlo zmení na červené **Zastaviť** a zobrazuje živý priebeh (`[x/y | a/b] Spracovávam HDR: zdroj.png | výstup.ext`). Po kliknutí na **Zastaviť** a potvrdení (**Áno / Nie**) sa spracovanie okamžite preruší a nedokončený dočasný súbor sa zmaže.
   - Po dokončení sa zobrazí súhrnný dialóg s počtami, trvaním a tlačidlami **Otvoriť výstup**, **Otvoriť logy** a **Zavrieť**.
6. **Vzhľad, jazyk a aktualizácie (ľavá ikonová lišta):**
   - V **Nastaveniach aplikácie** (ozubené koliesko) možno okamžite prepnúť **Svetlú / Tmavú / Systémovú tému** a jazyk **EN / SK / CZ** bez reštartu (`settings_app.ini` + `settings_data.cfg`).
   - V spodnej časti lišty nájdete aj **Skontrolovať aktualizácie**, **Pomocník** a **O aplikácii**.

---

## 4. Ako zvoliť vhodný kodek a JPEG enkodér

| Formát / Enkodér | Kedy ho zvoliť | Poznámky a kompromisy |
|---|---|---|
| **JPEG (`libjpeg-turbo`, predvolený)** | Fotografie s **jemnými plynulými prechodmi** — čistá obloha, lesklý lak auta, štúdiové pozadia, jemné tiene, hladké steny — kde je prioritou **minimálny banding**. | Najbezpečnejšia predvolená voľba pre všetky typy fotiek. Pri rovnakom čísle kvality má väčší súbor než `jpegli`, ale zachováva čistejšie mikroprechody bez pruhovania. |
| **JPEG (`jpegli`)** | **Bohato textúrované a detailné scény** (príroda, lístie, mestské scenérie, látky, reportáž), kde chcete **o ~20–30 % menšie súbory** pri porovnateľnej ostrosti a vernosti farieb. | Používa psychovizuálnu adaptívnu kvantizáciu (`zero-bias`), ktorá môže na hladkých prechodoch vytvárať **viditeľnejší banding** než `libjpeg-turbo`. Pri fotkách s hladkou oblohou či lakom preto odporúčame ostať na `libjpeg-turbo`. |
| **JPEG XL (`.jxl`)** | Najvyšší pomer kvality k veľkosti pre SDR aj HDR (`_HDR-PQ` a ISO 21496-1 `jhgm` Gain Map) prakticky bez bandingu. | Novší formát – overte si podporu v cieľovom prehliadači alebo službe. |
| **HEIC (`.heic`)** | Kompaktný 8-bit SDR a 10-bit PQ / `tmap` Gain Map HDR s hardvérovým GPU dekódovaním na Windows 11, macOS a iOS. | Pomalšie enkódovanie než JPEG (`x265`). |
| **AVIF (`.avif`)** | Webový a multiplatformový kompaktný 8-bit SDR a 10-bit PQ / Gain Map HDR (`libavif` + `aom`). | Najpomalšie enkódovanie (`aom`), ale výborná kompresia na web. |
| **OpenEXR (`.exr`, len HDR)** | Archívne lineárne 16-bit half-float Rec.2020 master súbory na ďalší grading alebo budúci re-export. | Väčšie súbory; predvolená kompresia `LJ2K` (HTJ2K) ponúka najlepší pomer rýchlosti a veľkosti. |

---

## 5. Riešenie bežných problémov (FAQ)

- **Upozornenie Windows SmartScreen pri prvom spustení:** EXE nie je digitálne podpísané plateným certifikátom – kliknite na **Ďalšie informácie → Napriek tomu spustiť**.
- **Kde nájdem skonvertované súbory a logy?** Skonvertované fotky sú v `<vybraný priečinok>\output\`. Logy behu (`run_*.log` a `run_*_errors.log`) sa ukladajú do `%APPDATA%\TrueHDRPhotoConverter\logs\` (alebo `data\logs\` v prenosnom režime) a otvoríte ich priamo tlačidlom **Otvoriť logy**.
- **Pri jednej fotke zlyhal konkrétny kodek:** Aplikácia krok raz zopakuje a plynulo pokračuje ostatnými kodekmi a fotkami; detail chyby nájdete v chybovom logu cez **Otvoriť logy**.
