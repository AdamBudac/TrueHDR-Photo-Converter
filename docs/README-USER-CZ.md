# 📖 Uživatelská příručka (`README-USER-CZ.md`)

[English](./README-USER.md) | [Slovenčina](./README-USER-SK.md) | **Čeština**

Tento návod je určen pro koncového uživatele aplikace **TrueHDR Photo Converter (`v5.0.0`)**.

---

## 1. O aplikaci

- Automaticky roztřídí, přejmenuje a zkonvertuje exportované SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) **PNG** fotografie do moderních formátů: **JPEG**, **Ultra HDR JPEG (Gain Map)**, **JPEG XL (PQ & `jhgm` Gain Map)**, **HEIC (PQ & `tmap` Gain Map)**, **AVIF (PQ & Gain Map)** a **OpenEXR (HDR)**.
- Nejprve kontroluje **skutečná barevná metadata PNG** (`cICP` PQ/HLG, ICC `cicp`/PQ/HLG profil, `cLLI`/`mDCV`) a při jejich absenci použije fallback podle přípony `_HDR` v názvu — takže automaticky rozpozná exporty z Lightroomu i HDR screenshoty z HDRFrame.
- Nikdy nepřepisuje původní soubory – všechny výstupy bezpečně ukládá do podsložky `output/` ve vybraném adresáři.

---

## 2. Požadavky a spuštění

- **Operační systém:** Windows 11 (doporučený) / Windows 10 (64-bit)
- **Další požadavky:** Žádné — přenosný balík (`dist/TrueHDRPhotoConverter/`) je kompletně samostatný (`.NET 10` + WinUI 3 + nativní C++23 jádro `TrueHDRCore.dll`, bez externích CLI nástrojů).
- Spusťte přímo **`TrueHDRPhotoConverter.exe`** ze složky vydání.

---

## 3. Ovládání a první kroky

1. **Nastavení (levá horní karta):**
   - Pomocí **Načíst nastavení** / **Uložit nastavení** načtete nebo uložíte konfiguraci (`settings_data.cfg`).
   - Klikněte na **Vybrat složku s obrázky** a zvolte složku s PNG fotkami, případně **Otevřít výstup** pro rychlé otevření `output/`.
   - Složka je sledována automaticky (`FileSystemWatcher`) při přidání, přejmenování nebo smazání PNG souborů; k dispozici je i tlačítko **Obnovit** vedle cesty.
2. **Název (pravá horní karta):**
   - **Přejmenovat:** Zapne/vypne přejmenování a nastaví prefix (výchozí `Image`).
   - **Přidat mezeru:** Automaticky vloží mezeru mezi prefix a číslo (např. `Dovolena 1`), pokud prefix již nekončí mezerou, `_` nebo `-`.
   - **Počítadlo & Doplnění nul:** Počáteční číslo (`0`–`999 999 999 999`) a automatické/ruční doplnění nul (`1`–`99` číslic) s čistým jednořádkovým náhledem (`Dovolena 1.ext`). Nad číselnými poli a rozbalovacími seznamy stačí otočit kolečkem myši bez kliknutí.
3. **Kodeky a kvalita (levá spodní karta):**
   - Zaškrtněte požadované formáty **JPEG**, **JPEG XL**, **HEIC**, **AVIF** (kvalita `0`–`100`) a **EXR (pouze HDR)** (všech 14 OpenEXR kompresí, výchozí `LJ2K (Ztrátová HTJ2K)`).
4. **SDR/HDR výstup (pravá spodní karta):**
   - **SDR:** Zpracuje běžné 8-bit SDR PNG fotky.
   - **HDR/PQ:** Vytvoří 10-bit/PQ Rec.2020 výstupy (`_HDR-PQ.jxl`, `_HDR-PQ.heic`, `_HDR-PQ.avif`).
   - **HDR/GainMap (SDR First):** Vytvoří mobilně kompatibilní ISO 21496-1 SDR-first Gain Map výstupy (`_HDR-GM-SF.jpg`, `_HDR-GM-SF.jxl`, `_HDR-GM-SF.heic`, `_HDR-GM-SF.avif`) z párového SDR + HDR PNG (nebo automatickým SDR fallbackem).
   - **HDR/GainMap (HDR First):** Vytvoří Adobe HDR-first PQ + Gain Map výstupy (`_HDR-GM-HF.jxl`, `_HDR-GM-HF.heic`, `_HDR-GM-HF.avif`); lze spustit samostatně i společně se `SDR First`.
   - *Poznámka:* `EXR (pouze HDR)` vytváří lineární Rec.2020 `_HDR.exr` nezávisle na přepínačích `HDR/PQ` a `HDR/GainMap`.
5. **Zpracování (spodní karta):**
   - Klikněte na **Zpracovat obrázky**. Během běhu se tlačítko změní na červené **Zastavit** a zobrazuje živý průběh (`[x/y | a/b] Zpracovávám HDR: zdroj.png | výstup.ext`). Po kliknutí na **Zastavit** a potvrzení (**Ano / Ne**) se zpracování okamžitě přeruší a nedokončený dočasný soubor se smaže.
   - Po dokončení se zobrazí souhrnný dialog s počty, dobou trvání a tlačítky **Otevřít výstup**, **Otevřít logy** a **Zavřít**.
6. **Vzhled, jazyk a aktualizace (levá ikonová lišta):**
   - V **Nastavení aplikace** (ozubené kolečko) lze okamžitě přepnout **Světlý / Tmavý / Systémový motiv** a jazyk **EN / SK / CZ** bez restartu (`settings_app.ini` + `settings_data.cfg`).
   - Ve spodní části lišty najdete také **Zkontrolovat aktualizace**, **Nápověda** a **O aplikaci**.

---

## 4. Řešení běžných problémů (FAQ)

- **Upozornění Windows SmartScreen při prvním spuštění:** EXE není digitálně podepsáno placeným certifikátem – klikněte na **Další informace → Přesto spustit**.
- **Kde najdu zkonvertované soubory a logy?** Zkonvertované fotky jsou v `<vybraná složka>\output\`. Logy běhu (`run_*.log` a `run_*_errors.log`) se ukládají do `%APPDATA%\TrueHDRPhotoConverter\logs\` (nebo `data\logs\` v přenosném režimu) a otevřete je přímo tlačítkem **Otevřít logy**.
- **U jedné fotky selhal konkrétní kodek:** Aplikace krok jednou zopakuje a plynule pokračuje ostatními kodeky a fotkami; detail chyby najdete v chybovém logu přes **Otevřít logy**.
