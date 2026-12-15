using System.Globalization;
using TrueHDR.Core.Models;

namespace TrueHDRPhotoConverter.Services;

/// <summary>
/// Instant runtime localization for English (EN), Slovak (SK), and Czech (CZ)
/// without restarting the application or resetting edited UI fields.
/// </summary>
public sealed class LocalizationService
{
    public string LanguageSetting { get; private set; } = "system";
    public string EffectiveLanguage { get; private set; } = "en";

    public void SetLanguage(string languageSetting)
    {
        LanguageSetting = languageSetting?.Trim().ToLowerInvariant() switch
        {
            "en" => "en",
            "sk" => "sk",
            "cs" or "cz" => "cs",
            _ => "system",
        };
        EffectiveLanguage = ResolveEffectiveLanguage(LanguageSetting);
    }

    public static string ResolveEffectiveLanguage(string setting)
    {
        if (setting is "en" or "sk" or "cs")
            return setting;

        string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        return iso switch
        {
            "sk" => "sk",
            "cs" => "cs",
            _ => "en",
        };
    }

    public string Get(string key)
    {
        if (Strings.TryGetValue(EffectiveLanguage, out var dict) && dict.TryGetValue(key, out string? value))
            return value;
        if (Strings["en"].TryGetValue(key, out string? fallback))
            return fallback;
        return key;
    }

    public string Format(string key, params object[] args) => string.Format(Get(key), args);

    public string FormatDuration(TimeSpan elapsed)
    {
        int totalSeconds = Math.Max(0, (int)Math.Round(elapsed.TotalSeconds, MidpointRounding.AwayFromZero));
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;

        string hText = $"{hours} {PluralUnit(hours, "Unit_Hour_1", "Unit_Hour_2_4", "Unit_Hour_Many")}";
        string mText = $"{minutes} {PluralUnit(minutes, "Unit_Min_1", "Unit_Min_2_4", "Unit_Min_Many")}";
        string sText = $"{seconds} {PluralUnit(seconds, "Unit_Sec_1", "Unit_Sec_2_4", "Unit_Sec_Many")}";

        if (hours > 0)
            return $"{hText} {mText} {sText}";
        if (minutes > 0)
            return $"{mText} {sText}";
        return sText;
    }

    private string PluralUnit(int n, string oneKey, string twoToFourKey, string manyKey)
    {
        if (EffectiveLanguage == "en")
            return Get(n == 1 ? oneKey : manyKey);

        // Slovak & Czech pluralization: 1 -> singular, 2..4 -> few, 0 & 5+ -> genitive plural
        if (n == 1) return Get(oneKey);
        if (n is >= 2 and <= 4) return Get(twoToFourKey);
        return Get(manyKey);
    }

    public string GetOutcomeHeadline(ProcessingOutcome outcome) => outcome switch
    {
        ProcessingOutcome.Clean => Get("Outcome_Clean"),
        ProcessingOutcome.Recovered => Get("Outcome_Recovered"),
        ProcessingOutcome.Partial => Get("Outcome_PartialFailure"),
        ProcessingOutcome.Fatal => Get("Outcome_Failed"),
        ProcessingOutcome.Cancelled => Get("Outcome_Cancelled"),
        _ => Get("Outcome_Clean"),
    };

    public string GetExrCompressionLabel(string key) => key.ToLowerInvariant() switch
    {
        "none" => Get("Exr_none"),
        "rle" => Get("Exr_rle"),
        "htj2k32" => Get("Exr_htj2k32"),
        "htj2k256" => Get("Exr_htj2k256"),
        "j2k" => Get("Exr_j2k"),
        "pxr24" => Get("Exr_pxr24"),
        "zips" => Get("Exr_zips"),
        "zip" => Get("Exr_zip"),
        "piz" => Get("Exr_piz"),
        "b44" => Get("Exr_b44"),
        "b44a" => Get("Exr_b44a"),
        "dwaa" => Get("Exr_dwaa"),
        "dwab" => Get("Exr_dwab"),
        "lj2k" => Get("Exr_lj2k"),
        _ => key.ToUpperInvariant(),
    };

    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = "TrueHDR Photo Converter",

            ["Nav_Converter"] = "Converter",
            ["Nav_Settings"] = "Application Settings",
            ["Nav_Updates"] = "Check for Updates",
            ["Nav_Help"] = "Help",
            ["Nav_About"] = "About",

            ["Sec_Settings"] = "Settings",
            ["Sec_Name"] = "Name",
            ["Sec_Codecs"] = "Codecs and quality",
            ["Sec_SdrHdr"] = "SDR/HDR output",
            ["Sec_Processing"] = "Processing",

            ["Btn_LoadSettings"] = "Load settings",
            ["Btn_SaveSettings"] = "Save settings",
            ["Btn_SelectDirectory"] = "Select image directory",
            ["Btn_OpenOutput"] = "Open output",
            ["Tip_RefreshDir"] = "Refresh folder contents",
            ["Ph_InputDir"] = "Select folder containing SDR / HDR PNG photos...",
            ["Chk_Rename"] = "Rename",
            ["Chk_AddSpace"] = "Add space",
            ["Tip_AddSpace"] = "Automatically insert a space between the prefix and counter (e.g. 'Image 1'), unless prefix already ends with ' ', '_', or '-'.",
            ["Chk_Counter"] = "Counter",
            ["Chk_Zerofill"] = "Zerofill",
            ["Cmb_Auto"] = "Auto",
            ["Cmb_Manual"] = "Manual",
            ["Detected_None"] = "No folder selected.",
            ["Detected_Format"] = "Detected {0} PNG file(s) ({3} photo group(s)): {1} SDR PNG · {2} HDR PNG",
            ["Preview_Original"] = "Preview: Original filenames preserved inside output/.",
            ["Preview_Format"] = "Preview: {0}",

            ["Codec_Jpeg"] = "JPEG",
            ["Tip_JpegEncoder"] = "JPEG encoder for SDR JPEG and Ultra HDR JPEG (8-bit 4:2:0 sRGB Baseline + optimized Huffman):\n• libjpeg-turbo (default): cleanest smooth gradients (sky, studio backdrops, glossy paint) with minimal banding.\n• jpegli: ~20–30% smaller files with strong detail/chroma retention on textured photos, but may introduce stronger banding in smooth gradients.",
            ["Codec_Jxl"] = "JPEG XL",
            ["Codec_Heic"] = "HEIC",
            ["Codec_Avif"] = "AVIF",
            ["Codec_Exr"] = "EXR (HDR only)",

            ["Exr_none"] = "NONE (Uncompressed)",
            ["Exr_rle"] = "RLE (Lossless)",
            ["Exr_htj2k32"] = "HTJ2K32 (Lossless)",
            ["Exr_htj2k256"] = "HTJ2K256 (Lossless)",
            ["Exr_j2k"] = "J2K (Lossless JPEG 2000)",
            ["Exr_pxr24"] = "PXR24 (Lossless 16-bit)",
            ["Exr_zips"] = "ZIPS / ZIP1 (Lossless)",
            ["Exr_zip"] = "ZIP16 (Lossless)",
            ["Exr_piz"] = "PIZ (Lossless)",
            ["Exr_b44"] = "B44 (Lossy)",
            ["Exr_b44a"] = "B44A (Lossy)",
            ["Exr_dwaa"] = "DWAA (Lossy DCT 32)",
            ["Exr_dwab"] = "DWAB (Lossy DCT 256)",
            ["Exr_lj2k"] = "LJ2K (Lossy HTJ2K)",

            ["Mode_Sdr"] = "SDR",
            ["Chk_SdrSuffix"] = "Add _SDR suffix",
            ["Tip_SdrSuffix"] = "Append _SDR to SDR filenames at the same position as _HDR (e.g. Image 1_SDR.jpg, Image 1_BW_SDR.jpg). Works with renaming enabled or disabled and never duplicates an existing _SDR suffix.",
            ["Mode_HdrPq"] = "HDR/PQ",
            ["Mode_HdrGmSf"] = "HDR/GainMap (SDR First)",
            ["Mode_HdrGmHf"] = "HDR/GainMap (HDR First)",
            ["Tip_Sdr"] = "Encode standard 8-bit sRGB SDR images (JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrPq"] = "Encode Rec.2020 PQ HDR images (_HDR-PQ: JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmSf"] = "Encode ISO 21496-1 SDR-first Gain Map HDR images (_HDR-GM-SF: JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmHf"] = "Encode Adobe-style HDR-first PQ + Gain Map images (_HDR-GM-HF: JPEG XL, HEIC, AVIF).",

            ["Btn_Process"] = "Process images",
            ["Btn_Stop"] = "Stop",
            ["Status_Ready"] = "Ready",
            ["Status_Starting"] = "Starting conversion...",
            ["Status_Copying"] = "Copying source files...",
            ["Status_ProcessingSdr"] = "Processing SDR",
            ["Status_ProcessingHdr"] = "Processing HDR",
            ["Status_Cancelling"] = "Stopping...",
            ["Status_CoreMissing"] = "TrueHDRCore.dll was not found next to the application.",
            ["Status_SettingsSaved"] = "Settings saved to {0}",
            ["Status_SettingsLoaded"] = "Settings loaded from {0}",
            ["Status_CompletedFormat"] = "{0} ({1})",
            ["Unit_Hour_1"] = "hour",
            ["Unit_Hour_2_4"] = "hours",
            ["Unit_Hour_Many"] = "hours",
            ["Unit_Min_1"] = "minute",
            ["Unit_Min_2_4"] = "minutes",
            ["Unit_Min_Many"] = "minutes",
            ["Unit_Sec_1"] = "second",
            ["Unit_Sec_2_4"] = "seconds",
            ["Unit_Sec_Many"] = "seconds",

            ["Outcome_Clean"] = "Processing completed",
            ["Outcome_Recovered"] = "Completed after retry",
            ["Outcome_PartialFailure"] = "Completed with warnings/errors",
            ["Outcome_Failed"] = "Processing failed",
            ["Outcome_Cancelled"] = "Processing cancelled",
            ["Outcome_NoFiles"] = "No supported files found",

            ["Dlg_SelectDirTitle"] = "Select image directory",
            ["Dlg_SelectDirMsg"] = "Please select a valid folder containing PNG images first.",
            ["Dlg_OverwriteTitle"] = "Output not empty",
            ["Dlg_OverwriteMsg"] = "The output folder '{0}' already exists. Do you want to overwrite existing files?",
            ["Dlg_OverwriteBtn"] = "Overwrite",
            ["Dlg_StopTitle"] = "Stop processing?",
            ["Dlg_StopMsg"] = "Are you sure you want to stop the current processing? Any unfinished file will be deleted.",
            ["Dlg_YesBtn"] = "Yes",
            ["Dlg_NoBtn"] = "No",
            ["Dlg_CancelBtn"] = "Cancel",
            ["Dlg_OkBtn"] = "OK",
            ["Dlg_CloseBtn"] = "Close",
            ["Dlg_OpenOutputBtn"] = "Open output",
            ["Dlg_OpenLogsBtn"] = "Open logs",
            ["Dlg_BrowseErrorTitle"] = "Folder Picker Error",
            ["Summary_Body"] = "Images processed: {0} / {1}\nSucceeded outputs: {2} (clean: {3}, recovered after retry: {4})\nFailed outputs: {5}\nElapsed: {6}",

            ["AppSettings_Title"] = "Application Settings",
            ["AppSettings_ThemeTitle"] = "Theme",
            ["AppSettings_ThemeDesc"] = "Switch between light, dark, or Windows system appearance.",
            ["Theme_System"] = "Automatic (system default)",
            ["Theme_Light"] = "Light",
            ["Theme_Dark"] = "Dark",
            ["AppSettings_LangTitle"] = "Language",
            ["AppSettings_LangDesc"] = "Changes apply immediately without restarting or clearing current converter fields.",
            ["Lang_System"] = "Automatic (system default)",
            ["Lang_En"] = "English",
            ["Lang_Sk"] = "Slovenčina",
            ["Lang_Cs"] = "Čeština",
            ["AppSettings_FilesTitle"] = "Configuration Files",
            ["AppSettings_FilesDesc"] = "Application preferences and converter configuration are stored separately:",
            ["AppSettings_OpenFolder"] = "Open settings folder",

            ["Updates_Title"] = "Check for Updates",
            ["Updates_Desc"] = "Check GitHub for the latest release of TrueHDR Photo Converter.",
            ["Updates_Current"] = "Installed version: {0}",
            ["Updates_BtnCheck"] = "Check now",
            ["Updates_Checking"] = "Checking for updates...",
            ["Updates_UpToDate"] = "You are up to date (version {0}).",
            ["Updates_NewerLocal"] = "You are running a newer version ({0}) than the latest GitHub release ({1}).",
            ["Updates_Available"] = "A new version {0} is available!",
            ["Updates_NotPublished"] = "No public GitHub release has been published yet.",
            ["Updates_Error"] = "Could not check for updates: {0}",
            ["Updates_OpenReleases"] = "Open GitHub Releases",

            ["Help_Title"] = "Help & Usage Guide",
            ["Help_QuickStartTitle"] = "Quick Start & Non-Destructive Workflow",
            ["Help_QuickStartBody"] =
                "1. Click 'Select image directory' to pick a folder with exported SDR 8-bit PNG and/or HDR 16-bit Rec.2020 PQ/HLG PNG photos.\n" +
                "2. Configure renaming (Prefix, Add space, Counter, Zerofill), select desired codecs and quality, and choose SDR/HDR output modes (including optional _SDR suffix). Hover over any numeric field or dropdown and use the mouse wheel to adjust values quickly.\n" +
                "3. Click 'Process images'. Original files are never modified — all renamed copies and converted outputs are saved inside the output/ subfolder (run logs are stored in the settings logs/ directory).\n" +
                "4. SDR vs HDR PNG files are detected automatically from real PNG color metadata first (cICP PQ/HLG, ICC cicp/PQ/HLG profile, cLLI/mDCV), falling back to filename suffix (_HDR) when color metadata is absent. Non-canonical PNG spaces (Display P3 / Adobe RGB SDR, HLG / Display P3 PQ HDR) are normalized automatically to sRGB / Rec.2020 PQ. Black & White sorting uses _BW (_BW, _BW_SDR, _BW_HDR, _HDR_BW) and existing _SDR suffixes are recognized for pairing.",
            ["Help_SuffixTitle"] = "Output File Naming & Suffixes",
            ["Help_SuffixBody"] =
                "• SDR (JPEG, JPEG XL, HEIC, AVIF): no extra suffix by default (e.g. Image 1.jpg, Image 1_BW.avif), or optional _SDR / _BW_SDR when 'Add _SDR suffix' is checked (e.g. Image 1_SDR.jpg, Image 1_BW_SDR.avif)\n" +
                "• HDR OpenEXR: keeps _HDR from source PNG (e.g. Image 1_HDR.exr, Image 1_BW_HDR.exr)\n" +
                "• HDR/PQ (JPEG XL, HEIC, AVIF): adds -PQ → _HDR-PQ / _BW_HDR-PQ\n" +
                "• HDR/GainMap SDR-first (JPEG, JPEG XL, HEIC, AVIF): adds -GM-SF → _HDR-GM-SF / _BW_HDR-GM-SF (mobile-compatible SDR base + HDR gain map)\n" +
                "• HDR/GainMap HDR-first (JPEG XL, HEIC, AVIF): adds -GM-HF → _HDR-GM-HF / _BW_HDR-GM-HF (Adobe-style 10-bit/PQ HDR base + SDR attenuation gain map)",
            ["Help_CodecsTitle"] = "Codec Technical Details",
            ["Help_CodecsBody"] =
                "• JPEG & Ultra HDR JPEG: 8-bit 4:2:0 sRGB SOF0 Baseline with optimized Huffman — selectable encoder (libjpeg-turbo default or jpegli) applies to both SDR JPEG and Ultra HDR JPEG (SDR base + 4:2:0 Gain Map). Choose libjpeg-turbo (default) for photos with smooth gradients (skies, glossy paint, studio backgrounds, subtle shadows) where avoiding banding is critical. Choose jpegli for richly textured/detailed scenes when you want ~20–30% smaller files at comparable sharpness (jpegli's adaptive quantization can introduce stronger banding in smooth gradients). Ultra HDR uses single-pass ISO 21496-1 Gain Map (offset 1/64, real peak headroom) and is always SDR-first (-SF) for maximum compatibility.\n" +
                "• ISO 21496-1 Gain Map Sizing & Quality (JPEG, AVIF, HEIC, JXL): Always 3-channel (4:2:0 in JPEG/AVIF/HEIC, XYB in JXL). For Q < 100, Gain Maps are downscaled 1/2 linearly via float32 log2 box averaging with adaptive quality (Q−10 for Q 80–99, 70 for Q 75–79, Q−5 for Q 15–74, 10 for Q 10–14) for ~3–5× smaller files with visually identical HDR rendering. At Q = 100, Gain Maps keep full 1:1 resolution and Q = 100 (lossless Modular in JXL).\n" +
                "• AVIF: 4×4 tile grid for fast parallel decoding, strict 4:2:0 subsampling, pure CICP colr(nclx) (1/13/1 full on SDR, 9/16/9 on 10-bit PQ — no redundant ICC bloat), and native ISO 21496-1 Gain Map (both -SF and -HF).\n" +
                "• HEIC: 512×512 grid tiling (multi-threaded decode compatible), explicit container colr(nclx), GPU hardware-decodable HEVC Main (8-bit) and Main 10 limited-range (10-bit PQ), plus native ISO/IEC 23008-12 tmap Gain Map (both -SF and -HF).\n" +
                "• JPEG XL: Lossy VarDCT (gaborish=1, effort=7, brotli_effort=11; Q=100 uses lossless Modular for Gain Maps), Rec.2020 PQ signaling, and native ISO 21496-1 jhgm Gain Map box (both -SF and -HF).\n" +
                "• EXR (HDR only): Linear 16-bit half-float Rec.2020 (whiteLuminance = 203.0), all 14 OpenEXR compressions (default LJ2K HTJ2K). Runs independently whenever EXR is enabled, even if HDR/PQ and HDR/GainMap are unchecked.",

            ["About_Title"] = "About TrueHDR Photo Converter",
            ["About_Description"] =
                "TrueHDR Photo Converter is a fast Windows 11 desktop and CLI automation tool for batch renaming, sorting, and converting SDR (8-bit sRGB) and True HDR (16-bit Rec.2020 PQ) photographic exports into JPEG, Ultra HDR JPEG, JPEG XL (PQ & Gain Map), HEIC (PQ & Gain Map), AVIF (PQ & Gain Map), and linear HDR OpenEXR using a native C++23 codec engine.",
            ["About_VersionLabel"] = "Application Version",
            ["About_WebLabel"] = "Web",
            ["About_RepoLabel"] = "GitHub",
            ["About_LibrariesTitle"] = "Bundled Libraries & Versions",

            ["Lib_DotNet"] = "Application runtime & headless domain core",
            ["Lib_WinUI"] = "Windows 11 Fluent Design UI & Mica backdrop",
            ["Lib_Core"] = "Native C++23 static codec engine",
            ["Lib_Png"] = "8-bit & 16-bit PNG I/O + iCCP / eXIf / XMP",
            ["Lib_JpegTurbo"] = "Default 4:2:0 Baseline JPEG encoding & decoding (cleanest gradients)",
            ["Lib_Jpegli"] = "Optional psychovisual 4:2:0 Baseline JPEG encoder (~20–30% smaller files)",
            ["Lib_UltraHdr"] = "ISO 21496-1 Ultra HDR JPEG Gain Map",
            ["Lib_Avif"] = "AVIF SDR, HDR PQ & ISO 21496-1 tmap Gain Map",
            ["Lib_Aom"] = "AV1 encoder for AVIF",
            ["Lib_Dav1d"] = "Fast AV1 decoder for verification",
            ["Lib_Heif"] = "HEIC 512×512 grid, Main/Main 10 & tmap Gain Map",
            ["Lib_X265"] = "HEVC encoder for SDR & 10-bit PQ HEIC",
            ["Lib_De265"] = "HEVC decoder",
            ["Lib_Jxl"] = "JPEG XL VarDCT & ISO 21496-1 jhgm Gain Map",
            ["Lib_OpenExr"] = "Linear 16-bit half-float Rec.2020 EXR (14 compressions)",
            ["Lib_OpenJph"] = "HTJ2K / LJ2K compression for OpenEXR",
            ["Lib_Imath"] = "Half-float & chromaticities math for OpenEXR",
            ["Lib_Lcms"] = "PNG color-space normalization (Display P3 / Adobe RGB → sRGB) & Rec.2020 ICC",
        },

        ["sk"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = "TrueHDR Photo Converter",

            ["Nav_Converter"] = "Konvertor",
            ["Nav_Settings"] = "Nastavenia aplikácie",
            ["Nav_Updates"] = "Skontrolovať aktualizácie",
            ["Nav_Help"] = "Pomocník",
            ["Nav_About"] = "O aplikácii",

            ["Sec_Settings"] = "Nastavenia",
            ["Sec_Name"] = "Názov",
            ["Sec_Codecs"] = "Kodeky a kvalita",
            ["Sec_SdrHdr"] = "SDR/HDR výstup",
            ["Sec_Processing"] = "Spracovanie",

            ["Btn_LoadSettings"] = "Načítať nastavenia",
            ["Btn_SaveSettings"] = "Uložiť nastavenia",
            ["Btn_SelectDirectory"] = "Vybrať priečinok s obrázkami",
            ["Btn_OpenOutput"] = "Otvoriť výstup",
            ["Tip_RefreshDir"] = "Obnoviť obsah priečinka",
            ["Ph_InputDir"] = "Vyberte priečinok s fotografiami SDR / HDR PNG...",
            ["Chk_Rename"] = "Premenovať",
            ["Chk_AddSpace"] = "Pridať medzeru",
            ["Tip_AddSpace"] = "Automaticky vloží medzeru medzi prefix a počítadlo (napr. 'Image 1'), ak prefix už nekončí medzerou, '_' alebo '-'.",
            ["Chk_Counter"] = "Počítadlo",
            ["Chk_Zerofill"] = "Doplnenie núl",
            ["Cmb_Auto"] = "Automaticky",
            ["Cmb_Manual"] = "Manuálne",
            ["Detected_None"] = "Nie je vybraný žiadny priečinok.",
            ["Detected_Format"] = "Nájdených {0} PNG súborov ({3} skupín fotiek): {1} SDR PNG · {2} HDR PNG",
            ["Preview_Original"] = "Náhľad: Pôvodné názvy súborov ostanú zachované v priečinku output/.",
            ["Preview_Format"] = "Náhľad: {0}",

            ["Codec_Jpeg"] = "JPEG",
            ["Tip_JpegEncoder"] = "JPEG enkodér pre SDR JPEG aj Ultra HDR JPEG (8-bit 4:2:0 sRGB Baseline + optimalizovaný Huffman):\n• libjpeg-turbo (predvolený): najčistejšie plynulé prechody (obloha, štúdiové pozadia, lesklý lak) s minimálnym bandingom.\n• jpegli: o ~20–30 % menšie súbory pri dobrej ostrosti detailov a farieb na textúrovaných scénach, no na hladkých prechodoch môže vznikať viditeľnejší banding.",
            ["Codec_Jxl"] = "JPEG XL",
            ["Codec_Heic"] = "HEIC",
            ["Codec_Avif"] = "AVIF",
            ["Codec_Exr"] = "EXR (len HDR)",

            ["Exr_none"] = "NONE (Bez kompresie)",
            ["Exr_rle"] = "RLE (Bezstratová)",
            ["Exr_htj2k32"] = "HTJ2K32 (Bezstratová)",
            ["Exr_htj2k256"] = "HTJ2K256 (Bezstratová)",
            ["Exr_j2k"] = "J2K (Bezstratová JPEG 2000)",
            ["Exr_pxr24"] = "PXR24 (Bezstratová 16-bit)",
            ["Exr_zips"] = "ZIPS / ZIP1 (Bezstratová)",
            ["Exr_zip"] = "ZIP16 (Bezstratová)",
            ["Exr_piz"] = "PIZ (Bezstratová)",
            ["Exr_b44"] = "B44 (Stratová)",
            ["Exr_b44a"] = "B44A (Stratová)",
            ["Exr_dwaa"] = "DWAA (Stratová DCT 32)",
            ["Exr_dwab"] = "DWAB (Stratová DCT 256)",
            ["Exr_lj2k"] = "LJ2K (Stratová HTJ2K)",

            ["Mode_Sdr"] = "SDR",
            ["Chk_SdrSuffix"] = "Pridať príponu _SDR",
            ["Tip_SdrSuffix"] = "Pridá príponu _SDR k názvom SDR fotiek na rovnakú pozíciu ako _HDR (napr. Image 1_SDR.jpg, Image 1_BW_SDR.jpg). Funguje so zapnutým aj vypnutým premenovaním a nikdy neduplikuje existujúcu príponu _SDR.",
            ["Mode_HdrPq"] = "HDR/PQ",
            ["Mode_HdrGmSf"] = "HDR/GainMap (SDR First)",
            ["Mode_HdrGmHf"] = "HDR/GainMap (HDR First)",
            ["Tip_Sdr"] = "Enkóduje štandardné 8-bit sRGB SDR fotky (JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrPq"] = "Enkóduje Rec.2020 PQ HDR fotky (_HDR-PQ: JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmSf"] = "Enkóduje ISO 21496-1 SDR-first Gain Map HDR fotky (_HDR-GM-SF: JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmHf"] = "Enkóduje Adobe HDR-first PQ + Gain Map fotky (_HDR-GM-HF: JPEG XL, HEIC, AVIF).",

            ["Btn_Process"] = "Spracovať obrázky",
            ["Btn_Stop"] = "Zastaviť",
            ["Status_Ready"] = "Pripravené",
            ["Status_Starting"] = "Spúšťam konverziu...",
            ["Status_Copying"] = "Kopírujem zdrojové súbory...",
            ["Status_ProcessingSdr"] = "Spracovávam SDR",
            ["Status_ProcessingHdr"] = "Spracovávam HDR",
            ["Status_Cancelling"] = "Zastavujem...",
            ["Status_CoreMissing"] = "Knižnica TrueHDRCore.dll nebola nájdená vedľa aplikácie.",
            ["Status_SettingsSaved"] = "Nastavenia uložené do {0}",
            ["Status_SettingsLoaded"] = "Nastavenia načítané z {0}",
            ["Status_CompletedFormat"] = "{0} ({1})",
            ["Unit_Hour_1"] = "hodina",
            ["Unit_Hour_2_4"] = "hodiny",
            ["Unit_Hour_Many"] = "hodín",
            ["Unit_Min_1"] = "minúta",
            ["Unit_Min_2_4"] = "minúty",
            ["Unit_Min_Many"] = "minút",
            ["Unit_Sec_1"] = "sekunda",
            ["Unit_Sec_2_4"] = "sekundy",
            ["Unit_Sec_Many"] = "sekúnd",

            ["Outcome_Clean"] = "Spracovanie dokončené",
            ["Outcome_Recovered"] = "Dokončené po opakovanom pokuse",
            ["Outcome_PartialFailure"] = "Dokončené s upozorneniami/chybami",
            ["Outcome_Failed"] = "Spracovanie zlyhalo",
            ["Outcome_Cancelled"] = "Spracovanie bolo zastavené",
            ["Outcome_NoFiles"] = "Nenašli sa žiadne podporované súbory",

            ["Dlg_SelectDirTitle"] = "Vyberte priečinok s obrázkami",
            ["Dlg_SelectDirMsg"] = "Najprv vyberte platný priečinok obsahujúci PNG obrázky.",
            ["Dlg_OverwriteTitle"] = "Výstupný priečinok nie je prázdny",
            ["Dlg_OverwriteMsg"] = "Priečinok '{0}' už existuje. Chcete prepísať existujúce súbory?",
            ["Dlg_OverwriteBtn"] = "Prepísať",
            ["Dlg_StopTitle"] = "Zastaviť spracovanie?",
            ["Dlg_StopMsg"] = "Naozaj chcete prerušiť prebiehajúce spracovanie? Nedokončený súbor bude zmazaný.",
            ["Dlg_YesBtn"] = "Áno",
            ["Dlg_NoBtn"] = "Nie",
            ["Dlg_CancelBtn"] = "Zrušiť",
            ["Dlg_OkBtn"] = "OK",
            ["Dlg_CloseBtn"] = "Zavrieť",
            ["Dlg_OpenOutputBtn"] = "Otvoriť výstup",
            ["Dlg_OpenLogsBtn"] = "Otvoriť logy",
            ["Dlg_BrowseErrorTitle"] = "Chyba výberu priečinka",
            ["Summary_Body"] = "Spracované obrázky: {0} / {1}\nÚspešné výstupy: {2} (čisté: {3}, opravené na 2. pokus: {4})\nZlyhané výstupy: {5}\nČas: {6}",

            ["AppSettings_Title"] = "Nastavenia aplikácie",
            ["AppSettings_ThemeTitle"] = "Téma vzhľadu",
            ["AppSettings_ThemeDesc"] = "Prepínanie medzi svetlou, tmavou alebo systémovou témou Windows.",
            ["Theme_System"] = "Automaticky (predvolená systémom)",
            ["Theme_Light"] = "Svetlá",
            ["Theme_Dark"] = "Tmavá",
            ["AppSettings_LangTitle"] = "Jazyk aplikácie",
            ["AppSettings_LangDesc"] = "Zmena jazyka sa prejaví okamžite bez reštartu a bez straty rozpracovaných hodnôt.",
            ["Lang_System"] = "Automaticky (predvolený systémom)",
            ["Lang_En"] = "English",
            ["Lang_Sk"] = "Slovenčina",
            ["Lang_Cs"] = "Čeština",
            ["AppSettings_FilesTitle"] = "Konfiguračné súbory",
            ["AppSettings_FilesDesc"] = "Nastavenia aplikácie a konfigurácia konvertora sa ukladajú oddelene:",
            ["AppSettings_OpenFolder"] = "Otvoriť priečinok s nastaveniami",

            ["Updates_Title"] = "Skontrolovať aktualizácie",
            ["Updates_Desc"] = "Overí na GitHube najnovšiu dostupnú verziu aplikácie TrueHDR Photo Converter.",
            ["Updates_Current"] = "Nainštalovaná verzia: {0}",
            ["Updates_BtnCheck"] = "Skontrolovať teraz",
            ["Updates_Checking"] = "Kontrolujem aktualizácie...",
            ["Updates_UpToDate"] = "Používate najnovšiu verziu ({0}).",
            ["Updates_NewerLocal"] = "Používate novšiu verziu ({0}) než posledné vydanie na GitHube ({1}).",
            ["Updates_Available"] = "K dispozícii je nová verzia {0}!",
            ["Updates_NotPublished"] = "Na GitHube zatiaľ nie je publikovaný žiadny verejný release.",
            ["Updates_Error"] = "Nepodarilo sa skontrolovať aktualizácie: {0}",
            ["Updates_OpenReleases"] = "Otvoriť GitHub Releases",

            ["Help_Title"] = "Pomocník a návod na použitie",
            ["Help_QuickStartTitle"] = "Rýchly postup a nedeštruktívne spracovanie",
            ["Help_QuickStartBody"] =
                "1. Kliknite na „Vybrať priečinok s obrázkami“ a zvoľte priečinok s exportovanými SDR 8-bit PNG a/alebo HDR 16-bit Rec.2020 PQ/HLG PNG fotografiami.\n" +
                "2. Nastavte premenovanie (Prefix, Pridať medzeru, Počítadlo, Doplnenie núl), zvoľte kodeky s kvalitou a zapnite požadované SDR/HDR výstupy (vrátane voliteľnej prípony _SDR). Nad ľubovoľným číselným poľom alebo výberovým zoznamom stačí pootočiť kolieskom myši (bez kliknutia).\n" +
                "3. Kliknite na „Spracovať obrázky“. Pôvodné súbory sa nikdy nemenia — všetky premenované kópie a konvertované výstupy sa uložia do podpriečinka output/ (logy behov sa ukladajú do priečinka logs/ pri nastaveniach).\n" +
                "4. SDR vs HDR PNG súbory sa detegujú automaticky najskôr zo skutočných PNG farebných metadát (cICP PQ/HLG, ICC profil s cicp/PQ/HLG, cLLI/mDCV) a pri ich absencii z prípony v názve (_HDR). Nekanonické farebné priestory PNG (Display P3 / Adobe RGB SDR, HLG / Display P3 PQ HDR) sa automaticky normalizujú do sRGB / Rec.2020 PQ. Triedenie na farebné / čiernobiele používa _BW (_BW, _BW_SDR, _BW_HDR, _HDR_BW) a existujúca prípona _SDR sa rozpozná pri párovaní.",
            ["Help_SuffixTitle"] = "Pomenovanie výstupných súborov a prípony",
            ["Help_SuffixBody"] =
                "• SDR (JPEG, JPEG XL, HEIC, AVIF): predvolene bez pridanej prípony (napr. Image 1.jpg, Image 1_BW.avif), alebo voliteľne _SDR / _BW_SDR pri zaškrtnutej voľbe „Pridať príponu _SDR“ (napr. Image 1_SDR.jpg, Image 1_BW_SDR.avif)\n" +
                "• HDR OpenEXR: zachová _HDR zo zdrojového PNG (napr. Image 1_HDR.exr, Image 1_BW_HDR.exr)\n" +
                "• HDR/PQ (JPEG XL, HEIC, AVIF): pridá -PQ → _HDR-PQ / _BW_HDR-PQ\n" +
                "• HDR/GainMap SDR-first (JPEG, JPEG XL, HEIC, AVIF): pridá -GM-SF → _HDR-GM-SF / _BW_HDR-GM-SF (mobilný štandard: SDR základ + HDR Gain Mapa)\n" +
                "• HDR/GainMap HDR-first (JPEG XL, HEIC, AVIF): pridá -GM-HF → _HDR-GM-HF / _BW_HDR-GM-HF (Adobe štýl: 10-bit/PQ HDR základ + SDR stlmovacia Gain Mapa)",
            ["Help_CodecsTitle"] = "Technické detaily kodekov",
            ["Help_CodecsBody"] =
                "• JPEG a Ultra HDR JPEG: 8-bit 4:2:0 sRGB SOF0 Baseline s optimalizovaným Huffmanom — voliteľný enkodér (predvolený libjpeg-turbo alebo jpegli) sa použije pre SDR JPEG aj pre obe vrstvy Ultra HDR JPEG (SDR základ + 4:2:0 Gain Mapa). Zvoľte libjpeg-turbo (predvolený) pre fotky s jemnými plynulými prechodmi (obloha, lesklý lak, štúdiové pozadia, jemné tiene), kde je prioritou čo najmenší banding. Zvoľte jpegli pri bohato textúrovaných/detailných scénach, ak chcete o ~20–30 % menšie súbory pri porovnateľnej ostrosti (adaptívna kvantizácia jpegli však môže zvýrazniť banding na hladkých plochách). Ultra HDR používa jednoprechodovú ISO 21496-1 Gain Mapu (offset 1/64, skutočný peak headroom) a je vždy SDR-first (-SF) pre maximálnu kompatibilitu.\n" +
                "• Rozlíšenie a kvalita ISO 21496-1 Gain Mapy (JPEG, AVIF, HEIC, JXL): Vždy 3-kanálová (4:2:0 pre JPEG/AVIF/HEIC, XYB pre JXL). Pre Q < 100 sa Gain Mapa zmenší na 1/2 lineárneho rozlíšenia cez float32 log2 box priemerovanie s adaptívnou kvalitou (Q−10 pre Q 80–99, 70 pre Q 75–79, Q−5 pre Q 15–74, 10 pre Q 10–14) pre 3–5× menšie súbory pri vizuálne identickom HDR. Pri Q = 100 ostáva plné rozlíšenie 1:1 a kvalita Q = 100 (v JXL bezstratový Modular).\n" +
                "• AVIF: 4×4 dlaždice pre rýchle viacvláknové dekódovanie, striktné 4:2:0, čisté CICP colr(nclx) (1/13/1 full pri SDR, 9/16/9 pri 10-bit PQ — bez nadbytočného ICC) a natívny ISO 21496-1 Gain Map (-SF aj -HF).\n" +
                "• HEIC: 512×512 grid dlaždice (kompatibilné s viacvláknovým dekódovaním MT), explicitný colr(nclx) box, GPU hardvérovo dekódovateľný HEVC Main (8-bit) a Main 10 limited-range (10-bit PQ), plus natívny ISO/IEC 23008-12 tmap Gain Map (-SF aj -HF).\n" +
                "• JPEG XL: Stratové VarDCT (gaborish=1, effort=7, brotli_effort=11; pri Q=100 bezstratový Modular pre Gain Mapu), Rec.2020 PQ signalizácia a natívny ISO 21496-1 jhgm Gain Map box (-SF aj -HF).\n" +
                "• EXR (len HDR): Lineárny 16-bit half-float Rec.2020 (whiteLuminance = 203.0), všetkých 14 kompresií OpenEXR (predvolená LJ2K HTJ2K). Spúšťa sa nezávisle vždy pri zapnutom EXR, aj keď sú HDR/PQ a HDR/GainMap vypnuté.",

            ["About_Title"] = "O aplikácii TrueHDR Photo Converter",
            ["About_Description"] =
                "TrueHDR Photo Converter je rýchla Windows 11 desktopová a CLI automatizačná aplikácia na hromadné premenovanie, triedenie a konverziu SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) fotografií do formátov JPEG, Ultra HDR JPEG, JPEG XL (PQ aj Gain Map), HEIC (PQ aj Gain Map), AVIF (PQ aj Gain Map) a lineárny HDR OpenEXR pomocou natívneho C++23 kodekového jadra.",
            ["About_VersionLabel"] = "Verzia aplikácie",
            ["About_WebLabel"] = "Web",
            ["About_RepoLabel"] = "GitHub",
            ["About_LibrariesTitle"] = "Použité knižnice a ich verzie",

            ["Lib_DotNet"] = "Aplikačný runtime a doménová logika",
            ["Lib_WinUI"] = "Windows 11 Fluent Design rozhranie a Mica pozadie",
            ["Lib_Core"] = "Natívne C++23 statické kodekové jadro",
            ["Lib_Png"] = "8-bit a 16-bit PNG I/O + iCCP / eXIf / XMP",
            ["Lib_JpegTurbo"] = "Predvolené 4:2:0 Baseline JPEG enkódovanie a dekódovanie (najčistejšie prechody)",
            ["Lib_Jpegli"] = "Voliteľný psychovizuálny 4:2:0 Baseline JPEG enkodér (~20–30 % menšie súbory)",
            ["Lib_UltraHdr"] = "ISO 21496-1 Ultra HDR JPEG Gain Map",
            ["Lib_Avif"] = "AVIF SDR, HDR PQ a ISO 21496-1 tmap Gain Map",
            ["Lib_Aom"] = "AV1 enkóder pre AVIF",
            ["Lib_Dav1d"] = "Rýchly AV1 dekóder pre verifikáciu",
            ["Lib_Heif"] = "HEIC 512×512 grid, Main/Main 10 a tmap Gain Map",
            ["Lib_X265"] = "HEVC enkóder pre SDR a 10-bit PQ HEIC",
            ["Lib_De265"] = "HEVC dekóder",
            ["Lib_Jxl"] = "JPEG XL VarDCT a ISO 21496-1 jhgm Gain Map",
            ["Lib_OpenExr"] = "Lineárny 16-bit half-float Rec.2020 EXR (14 kompresií)",
            ["Lib_OpenJph"] = "HTJ2K / LJ2K kompresia pre OpenEXR",
            ["Lib_Imath"] = "Half-float a chromatická matematika pre OpenEXR",
            ["Lib_Lcms"] = "Normalizácia farebného priestoru PNG (Display P3 / Adobe RGB → sRGB) a Rec.2020 ICC",
        },

        ["cs"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = "TrueHDR Photo Converter",

            ["Nav_Converter"] = "Konvertor",
            ["Nav_Settings"] = "Nastavení aplikace",
            ["Nav_Updates"] = "Zkontrolovat aktualizace",
            ["Nav_Help"] = "Nápověda",
            ["Nav_About"] = "O aplikaci",

            ["Sec_Settings"] = "Nastavení",
            ["Sec_Name"] = "Název",
            ["Sec_Codecs"] = "Kodeky a kvalita",
            ["Sec_SdrHdr"] = "SDR/HDR výstup",
            ["Sec_Processing"] = "Zpracování",

            ["Btn_LoadSettings"] = "Načíst nastavení",
            ["Btn_SaveSettings"] = "Uložit nastavení",
            ["Btn_SelectDirectory"] = "Vybrat složku s obrázky",
            ["Btn_OpenOutput"] = "Otevřít výstup",
            ["Tip_RefreshDir"] = "Obnovit obsah složky",
            ["Ph_InputDir"] = "Vyberte složku s fotografiemi SDR / HDR PNG...",
            ["Chk_Rename"] = "Přejmenovat",
            ["Chk_AddSpace"] = "Přidat mezeru",
            ["Tip_AddSpace"] = "Automaticky vloží mezeru mezi prefix a počítadlo (např. 'Image 1'), pokud prefix již nekončí mezerou, '_' nebo '-'.",
            ["Chk_Counter"] = "Počítadlo",
            ["Chk_Zerofill"] = "Doplnění nul",
            ["Cmb_Auto"] = "Automaticky",
            ["Cmb_Manual"] = "Ručně",
            ["Detected_None"] = "Není vybrána žádná složka.",
            ["Detected_Format"] = "Nalezeno {0} PNG souborů ({3} skupin fotek): {1} SDR PNG · {2} HDR PNG",
            ["Preview_Original"] = "Náhled: Původní názvy souborů zůstanou zachovány ve složce output/.",
            ["Preview_Format"] = "Náhled: {0}",

            ["Codec_Jpeg"] = "JPEG",
            ["Tip_JpegEncoder"] = "JPEG enkodér pro SDR JPEG i Ultra HDR JPEG (8-bit 4:2:0 sRGB Baseline + optimalizovaný Huffman):\n• libjpeg-turbo (výchozí): nejčistší plynulé přechody (obloha, studiové pozadí, lesklý lak) s minimálním bandingem.\n• jpegli: o ~20–30 % menší soubory při dobré ostrosti detailů a barev u texturovaných scén, ale na hladkých přechodech může vznikat výraznější banding.",
            ["Codec_Jxl"] = "JPEG XL",
            ["Codec_Heic"] = "HEIC",
            ["Codec_Avif"] = "AVIF",
            ["Codec_Exr"] = "EXR (pouze HDR)",

            ["Exr_none"] = "NONE (Bez komprese)",
            ["Exr_rle"] = "RLE (Bezztrátová)",
            ["Exr_htj2k32"] = "HTJ2K32 (Bezztrátová)",
            ["Exr_htj2k256"] = "HTJ2K256 (Bezztrátová)",
            ["Exr_j2k"] = "J2K (Bezztrátová JPEG 2000)",
            ["Exr_pxr24"] = "PXR24 (Bezztrátová 16-bit)",
            ["Exr_zips"] = "ZIPS / ZIP1 (Bezztrátová)",
            ["Exr_zip"] = "ZIP16 (Bezztrátová)",
            ["Exr_piz"] = "PIZ (Bezztrátová)",
            ["Exr_b44"] = "B44 (Ztrátová)",
            ["Exr_b44a"] = "B44A (Ztrátová)",
            ["Exr_dwaa"] = "DWAA (Ztrátová DCT 32)",
            ["Exr_dwab"] = "DWAB (Ztrátová DCT 256)",
            ["Exr_lj2k"] = "LJ2K (Ztrátová HTJ2K)",

            ["Mode_Sdr"] = "SDR",
            ["Chk_SdrSuffix"] = "Přidat příponu _SDR",
            ["Tip_SdrSuffix"] = "Přidá příponu _SDR k názvům SDR fotek na stejnou pozici jako _HDR (např. Image 1_SDR.jpg, Image 1_BW_SDR.jpg). Funguje se zapnutým i vypnutým přejmenováním a nikdy neduplikuje existující příponu _SDR.",
            ["Mode_HdrPq"] = "HDR/PQ",
            ["Mode_HdrGmSf"] = "HDR/GainMap (SDR First)",
            ["Mode_HdrGmHf"] = "HDR/GainMap (HDR First)",
            ["Tip_Sdr"] = "Enkóduje standardní 8-bit sRGB SDR fotky (JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrPq"] = "Enkóduje Rec.2020 PQ HDR fotky (_HDR-PQ: JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmSf"] = "Enkóduje ISO 21496-1 SDR-first Gain Map HDR fotky (_HDR-GM-SF: JPEG, JPEG XL, HEIC, AVIF).",
            ["Tip_HdrGmHf"] = "Enkóduje Adobe HDR-first PQ + Gain Map fotky (_HDR-GM-HF: JPEG XL, HEIC, AVIF).",

            ["Btn_Process"] = "Zpracovat obrázky",
            ["Btn_Stop"] = "Zastavit",
            ["Status_Ready"] = "Připraveno",
            ["Status_Starting"] = "Spouštím konverzi...",
            ["Status_Copying"] = "Kopíruji zdrojové soubory...",
            ["Status_ProcessingSdr"] = "Zpracovávám SDR",
            ["Status_ProcessingHdr"] = "Zpracovávám HDR",
            ["Status_Cancelling"] = "Zastavuji...",
            ["Status_CoreMissing"] = "Knihovna TrueHDRCore.dll nebyla nalezena vedle aplikace.",
            ["Status_SettingsSaved"] = "Nastavení uloženo do {0}",
            ["Status_SettingsLoaded"] = "Nastavení načteno z {0}",
            ["Status_CompletedFormat"] = "{0} ({1})",
            ["Unit_Hour_1"] = "hodina",
            ["Unit_Hour_2_4"] = "hodiny",
            ["Unit_Hour_Many"] = "hodin",
            ["Unit_Min_1"] = "minuta",
            ["Unit_Min_2_4"] = "minuty",
            ["Unit_Min_Many"] = "minut",
            ["Unit_Sec_1"] = "sekunda",
            ["Unit_Sec_2_4"] = "sekundy",
            ["Unit_Sec_Many"] = "sekund",

            ["Outcome_Clean"] = "Zpracování dokončeno",
            ["Outcome_Recovered"] = "Dokončeno po opakovaném pokusu",
            ["Outcome_PartialFailure"] = "Dokončeno s upozorněními/chybami",
            ["Outcome_Failed"] = "Zpracování selhalo",
            ["Outcome_Cancelled"] = "Zpracování bylo zastaveno",
            ["Outcome_NoFiles"] = "Nebyly nalezeny žádné podporované soubory",

            ["Dlg_SelectDirTitle"] = "Vyberte složku s obrázky",
            ["Dlg_SelectDirMsg"] = "Nejprve vyberte platnou složku obsahující PNG obrázky.",
            ["Dlg_OverwriteTitle"] = "Výstupní složka není prázdná",
            ["Dlg_OverwriteMsg"] = "Složka '{0}' již existuje. Chcete přepsat existující soubory?",
            ["Dlg_OverwriteBtn"] = "Přepsat",
            ["Dlg_StopTitle"] = "Zastavit zpracování?",
            ["Dlg_StopMsg"] = "Opravdu chcete přerušit probíhající zpracování? Nedokončený soubor bude smazán.",
            ["Dlg_YesBtn"] = "Ano",
            ["Dlg_NoBtn"] = "Ne",
            ["Dlg_CancelBtn"] = "Zrušit",
            ["Dlg_OkBtn"] = "OK",
            ["Dlg_CloseBtn"] = "Zavřít",
            ["Dlg_OpenOutputBtn"] = "Otevřít výstup",
            ["Dlg_OpenLogsBtn"] = "Otevřít logy",
            ["Dlg_BrowseErrorTitle"] = "Chyba výběru složky",
            ["Summary_Body"] = "Zpracované obrázky: {0} / {1}\nÚspěšné výstupy: {2} (čisté: {3}, opravené na 2. pokus: {4})\nSelhané výstupy: {5}\nČas: {6}",

            ["AppSettings_Title"] = "Nastavení aplikace",
            ["AppSettings_ThemeTitle"] = "Motiv vzhledu",
            ["AppSettings_ThemeDesc"] = "Přepínání mezi světlým, tmavým nebo systémovým motivem Windows.",
            ["Theme_System"] = "Automaticky (výchozí systémem)",
            ["Theme_Light"] = "Světlý",
            ["Theme_Dark"] = "Tmavý",
            ["AppSettings_LangTitle"] = "Jazyk aplikace",
            ["AppSettings_LangDesc"] = "Změna jazyka se projeví okamžitě bez restartu a bez ztráty aktuálních hodnot.",
            ["Lang_System"] = "Automaticky (výchozí systémem)",
            ["Lang_En"] = "English",
            ["Lang_Sk"] = "Slovenčina",
            ["Lang_Cs"] = "Čeština",
            ["AppSettings_FilesTitle"] = "Konfigurační soubory",
            ["AppSettings_FilesDesc"] = "Nastavení aplikace a konfigurace konvertoru se ukládají odděleně:",
            ["AppSettings_OpenFolder"] = "Otevřít složku s nastaveními",

            ["Updates_Title"] = "Zkontrolovat aktualizace",
            ["Updates_Desc"] = "Ověří na GitHubu nejnovější dostupnou verzi aplikace TrueHDR Photo Converter.",
            ["Updates_Current"] = "Nainstalovaná verze: {0}",
            ["Updates_BtnCheck"] = "Zkontrolovat nyní",
            ["Updates_Checking"] = "Kontroluji aktualizace...",
            ["Updates_UpToDate"] = "Používáte nejnovější verzi ({0}).",
            ["Updates_NewerLocal"] = "Používáte novější verzi ({0}) než poslední vydání na GitHubu ({1}).",
            ["Updates_Available"] = "Je k dispozici nová verze {0}!",
            ["Updates_NotPublished"] = "Na GitHubu zatím není publikován žádný veřejný release.",
            ["Updates_Error"] = "Nepodařilo se zkontrolovat aktualizace: {0}",
            ["Updates_OpenReleases"] = "Otevřít GitHub Releases",

            ["Help_Title"] = "Nápověda a návod k použití",
            ["Help_QuickStartTitle"] = "Rychlý postup a nedestruktivní zpracování",
            ["Help_QuickStartBody"] =
                "1. Klikněte na „Vybrat složku s obrázky“ a zvolte složku s exportovanými SDR 8-bit PNG a/nebo HDR 16-bit Rec.2020 PQ/HLG PNG fotografiemi.\n" +
                "2. Nastavte přejmenování (Prefix, Přidat mezeru, Počítadlo, Doplnění nul), zvolte kodeky s kvalitou a zapněte požadované SDR/HDR výstupy (včetně volitelné přípony _SDR). Nad libovolným číselným polem nebo výběrovým seznamem stačí otočit kolečkem myši (bez kliknutí).\n" +
                "3. Klikněte na „Zpracovat obrázky“. Původní soubory se nikdy nemění — všechny přejmenované kopie a konvertované výstupy se uloží do podsložky output/ (logy běhů se ukládají do složky logs/ u nastavení).\n" +
                "4. SDR vs HDR PNG soubory se detekují automaticky nejprve ze skutečných PNG barevných metadat (cICP PQ/HLG, ICC profil s cicp/PQ/HLG, cLLI/mDCV) a při jejich absenci z přípony v názvu (_HDR). Nekanonické barevné prostory PNG (Display P3 / Adobe RGB SDR, HLG / Display P3 PQ HDR) se automaticky normalizují do sRGB / Rec.2020 PQ. Třídění na barevné / černobílé používá _BW (_BW, _BW_SDR, _BW_HDR, _HDR_BW) a existující přípona _SDR se rozpozná při párování.",
            ["Help_SuffixTitle"] = "Pojmenování výstupních souborů a přípony",
            ["Help_SuffixBody"] =
                "• SDR (JPEG, JPEG XL, HEIC, AVIF): výchozí bez přidané přípony (např. Image 1.jpg, Image 1_BW.avif), nebo volitelně _SDR / _BW_SDR při zaškrtnuté volbě „Přidat příponu _SDR“ (např. Image 1_SDR.jpg, Image 1_BW_SDR.avif)\n" +
                "• HDR OpenEXR: zachová _HDR ze zdrojového PNG (např. Image 1_HDR.exr, Image 1_BW_HDR.exr)\n" +
                "• HDR/PQ (JPEG XL, HEIC, AVIF): přidá -PQ → _HDR-PQ / _BW_HDR-PQ\n" +
                "• HDR/GainMap SDR-first (JPEG, JPEG XL, HEIC, AVIF): přidá -GM-SF → _HDR-GM-SF / _BW_HDR-GM-SF (mobilní standard: SDR základ + HDR Gain Mapa)\n" +
                "• HDR/GainMap HDR-first (JPEG XL, HEIC, AVIF): přidá -GM-HF → _HDR-GM-HF / _BW_HDR-GM-HF (Adobe styl: 10-bit/PQ HDR základ + SDR tlumící Gain Mapa)",
            ["Help_CodecsTitle"] = "Technické detaily kodeků",
            ["Help_CodecsBody"] =
                "• JPEG a Ultra HDR JPEG: 8-bit 4:2:0 sRGB SOF0 Baseline s optimalizovaným Huffmanem — volitelný enkodér (výchozí libjpeg-turbo nebo jpegli) se použije pro SDR JPEG i pro obě vrstvy Ultra HDR JPEG (SDR základ + 4:2:0 Gain Mapa). Zvolte libjpeg-turbo (výchozí) pro fotky s jemnými plynulými přechody (obloha, lesklý lak, studiové pozadí, jemné stíny), kde je prioritou minimální banding. Zvolte jpegli pro bohatě texturované/detailní scény, pokud chcete o ~20–30 % menší soubory při srovnatelné ostrosti (adaptivní kvantizace jpegli však může zvýraznit banding na hladkých plochách). Ultra HDR používá jednoprůchodovou ISO 21496-1 Gain Mapu (offset 1/64, skutečný peak headroom) a je vždy SDR-first (-SF) pro maximální kompatibilitu.\n" +
                "• Rozlišení a kvalita ISO 21496-1 Gain Mapy (JPEG, AVIF, HEIC, JXL): Vždy 3kanálová (4:2:0 pro JPEG/AVIF/HEIC, XYB pro JXL). Pro Q < 100 se Gain Mapa zmenší na 1/2 lineárního rozlišení pomocí float32 log2 box průměrování s adaptivní kvalitou (Q−10 pro Q 80–99, 70 pro Q 75–79, Q−5 pro Q 15–74, 10 pro Q 10–14) pro 3–5× menší soubory při vizuálně identickém HDR. Při Q = 100 zůstává plné rozlišení 1:1 a kvalita Q = 100 (v JXL bezztrátový Modular).\n" +
                "• AVIF: 4×4 dlaždice pro rychlé vícevláknové dekódování, striktní 4:2:0, čisté CICP colr(nclx) (1/13/1 full u SDR, 9/16/9 u 10-bit PQ — bez nadbytečného ICC) a nativní ISO 21496-1 Gain Map (-SF i -HF).\n" +
                "• HEIC: 512×512 grid dlaždice (kompatibilní s vícevláknovým dekódováním MT), explicitní colr(nclx) box, GPU hardwarově dekódovatelný HEVC Main (8-bit) a Main 10 limited-range (10-bit PQ), plus nativní ISO/IEC 23008-12 tmap Gain Map (-SF i -HF).\n" +
                "• JPEG XL: Ztrátové VarDCT (gaborish=1, effort=7, brotli_effort=11; při Q=100 bezztrátový Modular pro Gain Mapu), Rec.2020 PQ signalizace a nativní ISO 21496-1 jhgm Gain Map box (-SF i -HF).\n" +
                "• EXR (pouze HDR): Lineární 16-bit half-float Rec.2020 (whiteLuminance = 203.0), všech 14 kompresí OpenEXR (výchozí LJ2K HTJ2K). Spouští se nezávisle vždy při zapnutém EXR, i když jsou HDR/PQ a HDR/GainMap vypnuté.",

            ["About_Title"] = "O aplikaci TrueHDR Photo Converter",
            ["About_Description"] =
                "TrueHDR Photo Converter je rychlá Windows 11 desktopová a CLI automatizační aplikace pro hromadné přejmenování, třídění a konverzi SDR (8-bit sRGB) a True HDR (16-bit Rec.2020 PQ) fotografií do formátů JPEG, Ultra HDR JPEG, JPEG XL (PQ i Gain Map), HEIC (PQ i Gain Map), AVIF (PQ i Gain Map) a lineární HDR OpenEXR pomocí nativního C++23 kodekového jádra.",
            ["About_VersionLabel"] = "Verze aplikace",
            ["About_WebLabel"] = "Web",
            ["About_RepoLabel"] = "GitHub",
            ["About_LibrariesTitle"] = "Použité knihovny a jejich verze",

            ["Lib_DotNet"] = "Aplikační runtime a doménová logika",
            ["Lib_WinUI"] = "Windows 11 Fluent Design rozhraní a Mica pozadí",
            ["Lib_Core"] = "Nativní C++23 statické kodekové jádro",
            ["Lib_Png"] = "8-bit a 16-bit PNG I/O + iCCP / eXIf / XMP",
            ["Lib_JpegTurbo"] = "Výchozí 4:2:0 Baseline JPEG enkódování a dekódování (nejčistší přechody)",
            ["Lib_Jpegli"] = "Volitelný psychovizuální 4:2:0 Baseline JPEG enkodér (~20–30 % menší soubory)",
            ["Lib_UltraHdr"] = "ISO 21496-1 Ultra HDR JPEG Gain Map",
            ["Lib_Avif"] = "AVIF SDR, HDR PQ a ISO 21496-1 tmap Gain Map",
            ["Lib_Aom"] = "AV1 enkodér pro AVIF",
            ["Lib_Dav1d"] = "Rychlý AV1 dekodér pro verifikaci",
            ["Lib_Heif"] = "HEIC 512×512 grid, Main/Main 10 a tmap Gain Map",
            ["Lib_X265"] = "HEVC enkodér pro SDR a 10-bit PQ HEIC",
            ["Lib_De265"] = "HEVC dekodér",
            ["Lib_Jxl"] = "JPEG XL VarDCT a ISO 21496-1 jhgm Gain Map",
            ["Lib_OpenExr"] = "Lineární 16-bit half-float Rec.2020 EXR (14 kompresí)",
            ["Lib_OpenJph"] = "HTJ2K / LJ2K komprese pro OpenEXR",
            ["Lib_Imath"] = "Half-float a chromatická matematika pro OpenEXR",
            ["Lib_Lcms"] = "Normalizace barevného prostoru PNG (Display P3 / Adobe RGB → sRGB) a Rec.2020 ICC",
        },
    };
}
