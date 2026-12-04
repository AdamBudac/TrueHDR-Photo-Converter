(() => {
  const I18N = {
    en: {
      nav_features: "Features",
      nav_codecs: "Codecs",
      nav_naming: "Naming",
      nav_download: "Download",
      hero_title_2: "Photo Batch Converter",
      hero_subtitle:
        "Fast native Windows 11 GUI and CLI automation tool that classifies, renames, and converts 8-bit sRGB and 16-bit Rec.2020 PQ PNG exports into JPEG, Ultra HDR, JPEG XL, HEIC, AVIF, and OpenEXR.",
      btn_download: "Download v{ver} (Windows x64)",
      btn_github: "View on GitHub",
      meta_platform: "Windows 11 / 10 (64-bit x64)",
      meta_size: "{size} Portable ZIP",
      meta_nondestructive: "100% Non-Destructive",
      theme_to_light: "Switch to light theme",
      theme_to_dark: "Switch to dark theme",
      preview_alt: "TrueHDR Photo Converter Windows 11 interface (English)",
      feat_kicker: "Highlights",
      feat_title: "Engineered for Color Accuracy & Speed",
      feat_desc:
        "Every encoder is compiled statically in native C++23 and cross-verified against official decoders for strict 4:2:0 subsampling, GPU hardware decoding, and ISO 21496-1 HDR Gain Map precision.",
      f1_title: "Real PNG HDR Metadata Detection",
      f1_desc:
        "Reads PNG cICP (PQ/HLG), embedded ICC cicp tags, and cLLI/mDCV headers directly without decoding pixels — recognizing Lightroom exports and HDRFrame screenshots even without _HDR in filenames.",
      f2_title: "Full ISO 21496-1 Gain Maps (SF & HF)",
      f2_desc:
        "Native Gain Map encoding across JPEG, AVIF, HEIC (tmap), and JPEG XL (jhgm) with standard 1/64 offset, real peak headroom, and both mobile SDR-first and Adobe HDR-first directions simultaneously.",
      f3_title: "GPU-Decodable HEIC & Tiled AVIF",
      f3_desc:
        "512×512 grid-tiled HEIC emitting pure Main / Main 10 profiles (never RExt) with explicit colr(nclx) for fast multi-threaded hardware decode, alongside 4×4 tiled 10-bit Rec.2020 PQ AVIF.",
      f4_title: "Instant Safe Stop & Non-Destructive",
      f4_desc:
        "Original PNGs are never touched — all results go into output/. Native encoding runs in an isolated worker process so confirmed Stop aborts in under 50 ms and cleans unfinished temp files immediately.",
      f5_title: "Authentic Windows 11 Fluent 2 UI",
      f5_desc:
        "Compact 2×2 dashboard on MicaAlt backdrop with automatic DPI-aware window height, live EN/SK/CZ languages, Light/Dark themes, automatic folder watching, and hover mouse-wheel controls.",
      f6_title: "Headless CLI & Split Config",
      f6_desc:
        "Script batch runs via --cli with identical codec quality and renaming rules. App preferences (settings_app.ini) and converter config (settings_data.cfg) stay cleanly separated.",
      codecs_kicker: "Native C++23 Engine",
      codecs_title: "Codec & HDR Capability Matrix",
      codecs_desc:
        "Compiled directly into TrueHDRCore.dll with strict 4:2:0 subsampling for JPEG, AVIF, and HEIC (native XYB for JPEG XL).",
      th_format: "Format",
      th_details: "Key Technical Specs",
      th_lib: "Native Library",
      td_jpeg: "Single-pass 4:2:0 base + 4:2:0 gain map, offset 1/64, true peak headroom, zero duplicate APP2",
      td_avif: "4×4 tile grid, pure CICP 1/13/1 (SDR) & 9/16/9 (PQ), in-RAM Gain Map",
      td_heic: "512×512 MT grid, explicit colr(nclx), limited-range 10-bit, GPU HW-decodable (no RExt)",
      td_jxl: "Lossy VarDCT (gaborish=1, effort=7, brotli_effort=11) + native ISO 21496-1 jhgm box",
      td_exr: "Linear half-float Rec.2020 (whiteLuminance=203.0), all 14 compressions (default LJ2K HTJ2K)",
      pill_hdr_only: "HDR only",
      naming_kicker: "Zero Collisions",
      naming_title: "Canonical Output Naming & Suffixes",
      naming_desc:
        "All modes (SDR, HDR/PQ, SDR-First Gain Map, HDR-First Gain Map, and OpenEXR) can run simultaneously on the same photo batch without overwriting each other.",
      suf_sdr: "SDR Color (JPEG, JXL, HEIC, AVIF)",
      suf_sdr_bw: "SDR Black & White",
      suf_pq: "HDR / PQ (JXL, HEIC, AVIF)",
      suf_gmsf: "HDR / GainMap SDR First (JPEG, JXL, HEIC, AVIF)",
      suf_gmhf: "HDR / GainMap HDR First (JXL, HEIC, AVIF)",
      suf_exr: "Linear HDR OpenEXR (independent)",
      cta_title: "Ready to Convert Your HDR Library?",
      cta_desc:
        "Download the self-contained Windows 11 / 10 (64-bit x64) portable ZIP. Extract anywhere and launch TrueHDRPhotoConverter.exe — no .NET runtime or external tools required.",
      btn_download_zip: "Download Portable ZIP",
      btn_all_releases: "All Releases",
      footer_releases: "Releases",
      footer_docs: "User Guide",
      footer_spec: "Specification",
      badge_text: "v{ver} · Windows 11 Native · .NET 10 + C++23",
    },
    sk: {
      nav_features: "Funkcie",
      nav_codecs: "Kodeky",
      nav_naming: "Pomenovanie",
      nav_download: "Stiahnuť",
      hero_title_2: "Dávkový konvertor fotografií",
      hero_subtitle:
        "Rýchla natívna Windows 11 aplikácia a CLI nástroj na rozpoznanie, premenovanie a konverziu 8-bit sRGB a 16-bit Rec.2020 PQ PNG fotiek do JPEG, Ultra HDR, JPEG XL, HEIC, AVIF a OpenEXR.",
      btn_download: "Stiahnuť v{ver} (Windows x64)",
      btn_github: "Otvoriť na GitHube",
      meta_platform: "Windows 11 / 10 (64-bit x64)",
      meta_size: "{size} Prenosný ZIP",
      meta_nondestructive: "100 % nedeštruktívne",
      theme_to_light: "Prepnúť na svetlú tému",
      theme_to_dark: "Prepnúť na tmavú tému",
      preview_alt: "Rozhranie TrueHDR Photo Converter pre Windows 11 (Slovenčina)",
      feat_kicker: "Kľúčové výhody",
      feat_title: "Navrhnuté pre farebnú presnosť a rýchlosť",
      feat_desc:
        "Každý enkóder je staticky skompilovaný v natívnom C++23 a overený proti oficiálnym dekodérom — striktné 4:2:0, GPU hardvérové dekódovanie a presné ISO 21496-1 HDR Gain Mapy.",
      f1_title: "Detekcia HDR zo skutočných PNG metadát",
      f1_desc:
        "Číta PNG hlavičky cICP (PQ/HLG), vnorené ICC cicp tagy a cLLI/mDCV bez dekódovania pixelov — automaticky rozpozná exporty z Lightroomu aj screenshoty z HDRFrame bez _HDR v názve.",
      f2_title: "Plné ISO 21496-1 Gain Mapy (SF aj HF)",
      f2_desc:
        "Natívne Gain Mapy pre JPEG, AVIF, HEIC (tmap) aj JPEG XL (jhgm) s normovým ofsetom 1/64, skutočným peak headroomom a simultánnou podporou SDR-First aj Adobe HDR-First.",
      f3_title: "GPU-dekódovateľný HEIC a dlaždicový AVIF",
      f3_desc:
        "512×512 grid HEIC s čistými profilmi Main / Main 10 (bez RExt) a explicitným colr(nclx) pre rýchle MT hardvérové dekódovanie, spolu so 4×4 dlaždicovým 10-bit PQ AVIF.",
      f4_title: "Okamžité bezpečné zastavenie a output/",
      f4_desc:
        "Originálne PNG ostávajú nedotknuté — výstupy idú do output/. Enkódovanie beží v izolovanom workeri, takže potvrdené Zastaviť ukončí prácu pod 50 ms a zmaže nedokončený súbor.",
      f5_title: "Natívny Windows 11 Fluent 2 dizajn",
      f5_desc:
        "Kompaktný 2×2 dashboard na MicaAlt pozadí, automatická DPI-aware výška okna, živé jazyky SK/CZ/EN, Svetlá/Tmavá téma, sledovanie priečinka a úprava hodnôt kolieskom myši.",
      f6_title: "Headless CLI a oddelené nastavenia",
      f6_desc:
        "Hromadná automatizácia cez --cli s rovnakou kvalitou a pravidlami premenovania. Preferencie aplikácie (settings_app.ini) a konvertora (settings_data.cfg) sú čisto oddelené.",
      codecs_kicker: "Natívne C++23 jadro",
      codecs_title: "Prehľad kodekov a HDR podpory",
      codecs_desc:
        "Skompilované priamo do TrueHDRCore.dll so striktným 4:2:0 pre JPEG, AVIF a HEIC (natívne XYB pre JPEG XL).",
      th_format: "Formát",
      th_details: "Technické parametre",
      th_lib: "Natívna knižnica",
      td_jpeg: "Jednoprechodový 4:2:0 základ + 4:2:0 Gain Mapa, offset 1/64, reálny peak headroom, bez duplicitných APP2",
      td_avif: "4×4 dlaždice, čistý CICP 1/13/1 (SDR) a 9/16/9 (PQ), Gain Mapa priamo v RAM",
      td_heic: "512×512 MT grid, explicitný colr(nclx), 10-bit limited-range, GPU HW-dekódovateľný (bez RExt)",
      td_jxl: "Stratové VarDCT (gaborish=1, effort=7, brotli_effort=11) + natívny ISO 21496-1 jhgm box",
      td_exr: "Lineárny 16-bit half-float Rec.2020 (whiteLuminance=203.0), všetkých 14 kompresií (default LJ2K HTJ2K)",
      pill_hdr_only: "Len HDR",
      naming_kicker: "Bez kolízií",
      naming_title: "Kanonické pomenovanie a prípony",
      naming_desc:
        "Všetky režimy (SDR, HDR/PQ, SDR-First Gain Map, HDR-First Gain Map aj OpenEXR) môžu bežať naraz bez vzájomného prepisovania.",
      suf_sdr: "SDR farebný (JPEG, JXL, HEIC, AVIF)",
      suf_sdr_bw: "SDR čiernobiely",
      suf_pq: "HDR / PQ (JXL, HEIC, AVIF)",
      suf_gmsf: "HDR / GainMap SDR First (JPEG, JXL, HEIC, AVIF)",
      suf_gmhf: "HDR / GainMap HDR First (JXL, HEIC, AVIF)",
      suf_exr: "Lineárny HDR OpenEXR (nezávislý)",
      cta_title: "Pripravený na konverziu HDR fotiek?",
      cta_desc:
        "Stiahnite si samostatný prenosný ZIP pre Windows 11 / 10 (64-bit x64). Stačí rozbaliť a spustiť TrueHDRPhotoConverter.exe — bez inštalácie .NET či externých nástrojov.",
      btn_download_zip: "Stiahnuť prenosný ZIP",
      btn_all_releases: "Všetky vydania",
      footer_releases: "Vydania",
      footer_docs: "Používateľská príručka",
      footer_spec: "Špecifikácia",
      badge_text: "v{ver} · Natívne pre Windows 11 · .NET 10 + C++23",
    },
    cs: {
      nav_features: "Funkce",
      nav_codecs: "Kodeky",
      nav_naming: "Pojmenování",
      nav_download: "Stáhnout",
      hero_title_2: "Dávkový konvertor fotografií",
      hero_subtitle:
        "Rychlá nativní Windows 11 aplikace a CLI nástroj pro rozpoznání, přejmenování a konverzi 8-bit sRGB a 16-bit Rec.2020 PQ PNG fotek do JPEG, Ultra HDR, JPEG XL, HEIC, AVIF a OpenEXR.",
      btn_download: "Stáhnout v{ver} (Windows x64)",
      btn_github: "Otevřít na GitHubu",
      meta_platform: "Windows 11 / 10 (64-bit x64)",
      meta_size: "{size} Přenosný ZIP",
      meta_nondestructive: "100 % nedestruktivní",
      theme_to_light: "Přepnout na světlý motiv",
      theme_to_dark: "Přepnout na tmavý motiv",
      preview_alt: "Rozhraní TrueHDR Photo Converter pro Windows 11 (Čeština)",
      feat_kicker: "Hlavní přednosti",
      feat_title: "Navrženo pro barevnou přesnost a rychlost",
      feat_desc:
        "Každý enkodér je staticky zkompilován v nativním C++23 a ověřen proti oficiálním dekodérům — striktní 4:2:0, GPU hardwarové dekódování a přesné ISO 21496-1 HDR Gain Mapy.",
      f1_title: "Detekce HDR ze skutečných PNG metadat",
      f1_desc:
        "Čte PNG hlavičky cICP (PQ/HLG), vložené ICC cicp tagy a cLLI/mDCV bez dekódování pixelů — automaticky rozpozná exporty z Lightroomu i screenshoty z HDRFrame bez _HDR v názvu.",
      f2_title: "Plné ISO 21496-1 Gain Mapy (SF i HF)",
      f2_desc:
        "Nativní Gain Mapy pro JPEG, AVIF, HEIC (tmap) i JPEG XL (jhgm) s normovým offsetem 1/64, skutečným peak headroomem a souběžnou podporou SDR-First i Adobe HDR-First.",
      f3_title: "GPU-dekódovatelný HEIC a dlaždicový AVIF",
      f3_desc:
        "512×512 grid HEIC s čistými profily Main / Main 10 (bez RExt) a explicitním colr(nclx) pro rychlé MT hardwarové dekódování, společně se 4×4 dlaždicovým 10-bit PQ AVIF.",
      f4_title: "Okamžité bezpečné zastavení a output/",
      f4_desc:
        "Originální PNG zůstávají nedotčena — výstupy jdou do output/. Enkódování běží v izolovaném workeru, takže potvrzené Zastavit ukončí práci pod 50 ms a smaže nedokončený soubor.",
      f5_title: "Nativní Windows 11 Fluent 2 vzhled",
      f5_desc:
        "Kompaktní 2×2 dashboard na MicaAlt pozadí, automatická DPI-aware výška okna, živé jazyky CZ/SK/EN, Světlý/Tmavý motiv, sledování složky a úprava hodnot kolečkem myši.",
      f6_title: "Headless CLI a oddělená nastavení",
      f6_desc:
        "Hromadná automatizace přes --cli se stejnou kvalitou a pravidly přejmenování. Preference aplikace (settings_app.ini) a konvertoru (settings_data.cfg) jsou čistě odděleny.",
      codecs_kicker: "Nativní C++23 jádro",
      codecs_title: "Přehled kodeků a HDR podpory",
      codecs_desc:
        "Zkompilováno přímo do TrueHDRCore.dll se striktním 4:2:0 pro JPEG, AVIF a HEIC (nativní XYB pro JPEG XL).",
      th_format: "Formát",
      th_details: "Technické parametry",
      th_lib: "Nativní knihovna",
      td_jpeg: "Jednoprůchodový 4:2:0 základ + 4:2:0 Gain Mapa, offset 1/64, reálný peak headroom, bez duplicitních APP2",
      td_avif: "4×4 dlaždice, čistý CICP 1/13/1 (SDR) a 9/16/9 (PQ), Gain Mapa přímo v RAM",
      td_heic: "512×512 MT grid, explicitní colr(nclx), 10-bit limited-range, GPU HW-dekódovatelný (bez RExt)",
      td_jxl: "Ztrátové VarDCT (gaborish=1, effort=7, brotli_effort=11) + nativní ISO 21496-1 jhgm box",
      td_exr: "Lineární 16-bit half-float Rec.2020 (whiteLuminance=203.0), všech 14 kompresí (výchozí LJ2K HTJ2K)",
      pill_hdr_only: "Jen HDR",
      naming_kicker: "Bez kolizí",
      naming_title: "Kanonické pojmenování a přípony",
      naming_desc:
        "Všechny režimy (SDR, HDR/PQ, SDR-First Gain Map, HDR-First Gain Map i OpenEXR) mohou běžet najednou bez vzájemného přepisování.",
      suf_sdr: "SDR barevný (JPEG, JXL, HEIC, AVIF)",
      suf_sdr_bw: "SDR černobílý",
      suf_pq: "HDR / PQ (JXL, HEIC, AVIF)",
      suf_gmsf: "HDR / GainMap SDR First (JPEG, JXL, HEIC, AVIF)",
      suf_gmhf: "HDR / GainMap HDR First (JXL, HEIC, AVIF)",
      suf_exr: "Lineární HDR OpenEXR (nezávislý)",
      cta_title: "Připraveni na konverzi HDR fotek?",
      cta_desc:
        "Stáhněte si samostatný přenosný ZIP pro Windows 11 / 10 (64-bit x64). Stačí rozbalit a spustit TrueHDRPhotoConverter.exe — bez instalace .NET či externích nástrojů.",
      btn_download_zip: "Stáhnout přenosný ZIP",
      btn_all_releases: "Všechna vydání",
      footer_releases: "Vydání",
      footer_docs: "Uživatelská příručka",
      footer_spec: "Specifikace",
      badge_text: "v{ver} · Nativně pro Windows 11 · .NET 10 + C++23",
    },
  };

  let releaseMeta = {
    version: "5.0.0",
    size: "41.6 MB",
    url: "https://github.com/AdamBudac/TrueHDR-Photo-Converter/releases",
    download_url: "https://github.com/AdamBudac/TrueHDR-Photo-Converter/releases/download/v5.0.0/TrueHDRPhotoConverter-v5.0.0-win-x64.zip",
  };

  function safeStorageGet(key) {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  function safeStorageSet(key, value) {
    try {
      localStorage.setItem(key, value);
    } catch {
      // Storage blocked in restricted privacy context
    }
  }

  let currentLang = detectInitialLang();
  let currentTheme = detectInitialTheme();

  function detectInitialLang() {
    const saved = safeStorageGet("truehdr_lang");
    if (saved && I18N[saved]) return saved;
    const nav = (navigator.language || "en").toLowerCase();
    if (nav.startsWith("sk")) return "sk";
    if (nav.startsWith("cs") || nav.startsWith("cz")) return "cs";
    return "en";
  }

  function detectInitialTheme() {
    const saved = safeStorageGet("truehdr_theme");
    if (saved === "light" || saved === "dark") return saved;
    const prefersLight = window.matchMedia && window.matchMedia("(prefers-color-scheme: light)").matches;
    return prefersLight ? "light" : "dark";
  }

  function updateThemeButtonTooltip() {
    const btn = document.getElementById("theme-toggle");
    if (!btn) return;
    const dict = I18N[currentLang] || I18N.en;
    const label = currentTheme === "dark" ? dict.theme_to_light : dict.theme_to_dark;
    btn.setAttribute("aria-label", label);
    btn.setAttribute("title", label);
  }

  function updatePreviewScreenshot() {
    const img = document.getElementById("hero-preview-img");
    if (!img) return;
    const dict = I18N[currentLang] || I18N.en;
    img.alt = dict.preview_alt;
    img.src = `./assets/screenshot-${currentLang}-${currentTheme}.png`;
  }

  function applyTheme(theme) {
    currentTheme = theme === "light" ? "light" : "dark";
    document.documentElement.setAttribute("data-theme", currentTheme);
    updateThemeButtonTooltip();
    updatePreviewScreenshot();
  }

  function initTheme() {
    applyTheme(currentTheme);
    const btn = document.getElementById("theme-toggle");
    if (btn) {
      btn.addEventListener("click", () => {
        const next = currentTheme === "dark" ? "light" : "dark";
        safeStorageSet("truehdr_theme", next);
        applyTheme(next);
      });
    }
  }

  function formatTemplate(str) {
    return str
      .replaceAll("{ver}", releaseMeta.version)
      .replaceAll("{size}", releaseMeta.size);
  }

  function applyLanguage(lang) {
    currentLang = I18N[lang] ? lang : "en";
    safeStorageSet("truehdr_lang", currentLang);
    document.documentElement.lang = currentLang;

    const dict = I18N[currentLang];
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key && dict[key]) {
        el.textContent = formatTemplate(dict[key]);
      }
    });

    const badge = document.getElementById("hero-version-badge");
    if (badge) badge.textContent = formatTemplate(dict.badge_text);

    const metaSize = document.getElementById("meta-size");
    if (metaSize) metaSize.textContent = formatTemplate(dict.meta_size);

    const heroBtn = document.getElementById("hero-download-btn");
    const ctaBtn = document.getElementById("cta-download-btn");
    const targetUrl = releaseMeta.download_url || releaseMeta.url;
    if (heroBtn && targetUrl) heroBtn.href = targetUrl;
    if (ctaBtn && targetUrl) ctaBtn.href = targetUrl;

    const docsLink = document.querySelector('[data-i18n="footer_docs"]');
    if (docsLink) {
      const suffix = currentLang === "sk" ? "-SK" : currentLang === "cs" ? "-CZ" : "";
      docsLink.href = `https://github.com/AdamBudac/TrueHDR-Photo-Converter/blob/main/docs/README-USER${suffix}.md`;
    }

    document.querySelectorAll(".lang-btn").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-lang") === currentLang);
    });

    updateThemeButtonTooltip();
    updatePreviewScreenshot();
  }

  function initLangSwitcher() {
    document.querySelectorAll(".lang-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        const lang = btn.getAttribute("data-lang");
        if (lang) applyLanguage(lang);
      });
    });
  }

  async function loadVersionMetadata() {
    try {
      const res = await fetch("./version.json", { cache: "no-cache" });
      if (!res.ok) return;
      const data = await res.json();
      if (data.version) releaseMeta.version = data.version;
      if (data.size) releaseMeta.size = data.size;
      if (data.url) releaseMeta.url = data.url;
      if (data.download_url) releaseMeta.download_url = data.download_url;
      applyLanguage(currentLang);
    } catch {
      // Fallback to embedded defaults when opened directly via file://
    }
  }

  function initNeonCards() {
    document.querySelectorAll(".card, .suffix-item").forEach((card) => {
      card.addEventListener("pointermove", (e) => {
        const rect = card.getBoundingClientRect();
        card.style.setProperty("--mx", `${e.clientX - rect.left}px`);
        card.style.setProperty("--my", `${e.clientY - rect.top}px`);
      });
    });
  }

  initTheme();
  initLangSwitcher();
  initNeonCards();
  applyLanguage(currentLang);
  loadVersionMetadata();
})();
