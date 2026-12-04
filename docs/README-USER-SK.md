# 📖 Používateľská príručka (`README-USER-SK.md`)

[English](./README-USER.md) | **Slovenčina** | [Čeština](./README-USER-CZ.md)

Tento návod je určený pre koncového používateľa aplikácie **TrueHDR Photo Converter (`v5.0.0`)**.

---

## 1. O aplikácii

- Automaticky roztriedi, premenuje a skonvertuje exportované SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) **PNG** fotografie do moderných formátov: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.
- Najskôr kontroluje **skutočné farebné metadáta PNG** (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV`) a pri ich absencii použije fallback podľa prípony `_HDR` v názve — takže automaticky rozpozná exporty z Lightroomu aj HDR screenshoty z HDRFrame.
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
4. **SDR/HDR výstup (pravá spodná karta):**
   - **SDR:** Spracuje bežné 8-bit SDR PNG fotky.
   - **HDR/PQ:** Vytvorí 10-bit/PQ Rec.2020 výstupy (`_HDR-PQ.jxl`, `_HDR-PQ.heic`, `_HDR-PQ.avif`).
   - **HDR/GainMap (SDR First):** Vytvorí mobilne kompatibilné ISO 21496-1 SDR-first Gain Map výstupy (`_HDR-GM-SF.jpg`, `_HDR-GM-SF.jxl`, `_HDR-GM-SF.heic`, `_HDR-GM-SF.avif`) z párového SDR + HDR PNG (alebo automatickým SDR fallbackom).
   - **HDR/GainMap (HDR First):** Vytvorí Adobe HDR-first PQ + Gain Map výstupy (`_HDR-GM-HF.jxl`, `_HDR-GM-HF.heic`, `_HDR-GM-HF.avif`); možno spustiť samostatne aj naraz so `SDR First`.
   - *Poznámka:* `EXR (len HDR)` vytvára lineárny Rec.2020 `_HDR.exr` nezávisle od prepínačov `HDR/PQ` a `HDR/GainMap`.
5. **Spracovanie (spodná karta):**
   - Kliknite na **Spracovať obrázky**. Počas behu sa tlačidlo zmení na červené **Zastaviť** a zobrazuje živý priebeh (`[x/y | a/b] Spracovávam HDR: zdroj.png | výstup.ext`). Po kliknutí na **Zastaviť** a potvrdení (**Áno / Nie**) sa spracovanie okamžite preruší a nedokončený dočasný súbor sa zmaže.
   - Po dokončení sa zobrazí súhrnný dialóg s počtami, trvaním a tlačidlami **Otvoriť výstup**, **Otvoriť logy** a **Zavrieť**.
6. **Vzhľad, jazyk a aktualizácie (ľavá ikonová lišta):**
   - V **Nastaveniach aplikácie** (ozubené koliesko) možno okamžite prepnúť **Svetlú / Tmavú / Systémovú tému** a jazyk **EN / SK / CZ** bez reštartu (`settings_app.ini` + `settings_data.cfg`).
   - V spodnej časti lišty nájdete aj **Skontrolovať aktualizácie**, **Pomocník** a **O aplikácii**.

---

## 4. Riešenie bežných problémov (FAQ)

- **Upozornenie Windows SmartScreen pri prvom spustení:** EXE nie je digitálne podpísané plateným certifikátom – kliknite na **Ďalšie informácie → Napriek tomu spustiť**.
- **Kde nájdem skonvertované súbory a logy?** Skonvertované fotky sú v `<vybraný priečinok>\output\`. Logy behu (`run_*.log` a `run_*_errors.log`) sa ukladajú do `%APPDATA%\TrueHDRPhotoConverter\logs\` (alebo `data\logs\` v prenosnom režime) a otvoríte ich priamo tlačidlom **Otvoriť logy**.
- **Pri jednej fotke zlyhal konkrétny kodek:** Aplikácia krok raz zopakuje a plynulo pokračuje ostatnými kodekmi a fotkami; detail chyby nájdete v chybovom logu cez **Otvoriť logy**.
