using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
}

public static class SettingsStore
{
    public const string AppIniFileName = "settings_app.ini";
    public const string DataCfgFileName = "settings_data.cfg";
    public const string LegacyJsonFileName = "settings.json";

    public static string AppDataConfigRoot()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "TrueHDRPhotoConverter");
    }

    public static bool IsPortableMode(string? baseDir = null)
    {
        string dir = baseDir ?? AppContext.BaseDirectory;
        return Directory.Exists(Path.Combine(dir, "data"))
            || File.Exists(Path.Combine(dir, ".portable"));
    }

    public static string ResolveSettingsDir(string? baseDir = null)
    {
        string dir = baseDir ?? AppContext.BaseDirectory;
        if (IsPortableMode(dir))
            return Path.Combine(dir, "data");

        string cwdData = Path.Combine(Environment.CurrentDirectory, "data");
        if (File.Exists(Path.Combine(cwdData, DataCfgFileName))
            || File.Exists(Path.Combine(cwdData, AppIniFileName))
            || File.Exists(Path.Combine(cwdData, LegacyJsonFileName)))
        {
            return cwdData;
        }

        return AppDataConfigRoot();
    }

    public static string ResolveAppIniPath(string? baseDir = null) =>
        Path.Combine(ResolveSettingsDir(baseDir), AppIniFileName);

    public static string ResolveSettingsPath(string? baseDir = null) =>
        Path.Combine(ResolveSettingsDir(baseDir), DataCfgFileName);

    public static string ResolveLogsDir(string? baseDir = null)
    {
        string path = Path.Combine(ResolveSettingsDir(baseDir), "logs");
        Directory.CreateDirectory(path);
        return path;
    }

    // -----------------------------------------------------------------------
    // App preferences: settings_app.ini
    // -----------------------------------------------------------------------

    public static AppPreferences LoadAppPreferences(string path, bool createIfMissing = true)
    {
        if (!File.Exists(path))
        {
            var fresh = new AppPreferences().Normalize();
            if (createIfMissing)
            {
                try { SaveAppPreferences(fresh, path); } catch { /* ignore read-only locations */ }
            }
            return fresh;
        }

        var prefs = new AppPreferences();
        try
        {
            foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';') || line.StartsWith('['))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line[..eq].Trim();
                string val = line[(eq + 1)..].Trim();

                if (key.Equals("Language", StringComparison.OrdinalIgnoreCase))
                    prefs.Language = val;
                else if (key.Equals("Theme", StringComparison.OrdinalIgnoreCase))
                    prefs.Theme = val;
            }
        }
        catch
        {
            return new AppPreferences().Normalize();
        }
        return prefs.Normalize();
    }

    public static void SaveAppPreferences(AppPreferences prefs, string path)
    {
        prefs.Normalize();
        string? parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        var sb = new StringBuilder();
        sb.AppendLine("[App]");
        sb.AppendLine($"Language={prefs.Language}");
        sb.AppendLine($"Theme={prefs.Theme}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    // -----------------------------------------------------------------------
    // Converter configuration: settings_data.cfg (with seamless legacy JSON read)
    // -----------------------------------------------------------------------

    public static AppSettings Load(string path)
    {
        string targetPath = path;
        if (!File.Exists(targetPath))
        {
            // Fallback to legacy settings.json in the same directory if migrating from earlier build
            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                string legacy = Path.Combine(dir, LegacyJsonFileName);
                if (File.Exists(legacy))
                    targetPath = legacy;
                else
                    return new AppSettings().Normalize();
            }
            else
            {
                return new AppSettings().Normalize();
            }
        }

        try
        {
            string raw = File.ReadAllText(targetPath, Encoding.UTF8);
            string trimmed = raw.TrimStart();
            if (trimmed.StartsWith('{'))
                return ParseLegacyJson(raw);

            return ParseCfg(raw);
        }
        catch
        {
            return new AppSettings().Normalize();
        }
    }

    public static void Save(AppSettings settings, string path)
    {
        settings.Normalize();
        string? parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        var sb = new StringBuilder();
        sb.AppendLine("[General]");
        sb.AppendLine($"last_input_dir={settings.LastInputDir ?? ""}");
        sb.AppendLine();
        sb.AppendLine("[Renaming]");
        sb.AppendLine($"rename_enabled={FormatBool(settings.RenameEnabled)}");
        sb.AppendLine($"prefix={settings.Prefix}");
        sb.AppendLine($"space_after_prefix={FormatBool(settings.SpaceAfterPrefix)}");
        sb.AppendLine($"counter_enabled={FormatBool(settings.CounterEnabled)}");
        sb.AppendLine($"start_counter={settings.StartCounter.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"zero_fill_enabled={FormatBool(settings.ZeroFillEnabled)}");
        sb.AppendLine($"zero_fill_mode={settings.ZeroFillMode}");
        sb.AppendLine($"zero_fill_digits={settings.ZeroFillDigits.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine();
        sb.AppendLine("[Processing]");
        sb.AppendLine($"sdr_enabled={FormatBool(settings.SdrEnabled)}");
        sb.AppendLine($"sdr_suffix_enabled={FormatBool(settings.SdrSuffixEnabled)}");
        sb.AppendLine($"hdr_pq_enabled={FormatBool(settings.HdrPqEnabled)}");
        sb.AppendLine($"hdr_gm_enabled={FormatBool(settings.HdrGmEnabled)}");
        sb.AppendLine($"hdr_gm_hf_enabled={FormatBool(settings.HdrGmHfEnabled)}");
        sb.AppendLine();
        sb.AppendLine("[Codecs]");
        sb.AppendLine($"jpeg_enabled={FormatBool(settings.IsCodecEnabled("jpeg"))}");
        sb.AppendLine($"jpeg_quality={settings.GetQuality("jpeg", 95).ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"jpeg_encoder={settings.JpegEncoder}");
        sb.AppendLine($"jpegxl_enabled={FormatBool(settings.IsCodecEnabled("jpegxl"))}");
        sb.AppendLine($"jpegxl_quality={settings.GetQuality("jpegxl", 90).ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"heic_enabled={FormatBool(settings.IsCodecEnabled("heic"))}");
        sb.AppendLine($"heic_quality={settings.GetQuality("heic", 85).ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"avif_enabled={FormatBool(settings.IsCodecEnabled("avif"))}");
        sb.AppendLine($"avif_quality={settings.GetQuality("avif", 85).ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"exr_enabled={FormatBool(settings.IsCodecEnabled("exr"))}");
        sb.AppendLine($"exr_compression={settings.ExrCompression}");
        sb.AppendLine($"exr_dwa_level={settings.ExrDwaLevel.ToString(CultureInfo.InvariantCulture)}");

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static AppSettings ParseCfg(string raw)
    {
        var s = new AppSettings();
        foreach (string rawLine in raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';') || line.StartsWith('['))
                continue;

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;

            string key = line[..eq].Trim().ToLowerInvariant();
            string val = line[(eq + 1)..].Trim();

            switch (key)
            {
                case "last_input_dir":
                    s.LastInputDir = string.IsNullOrWhiteSpace(val) ? null : val;
                    break;
                case "rename_enabled": s.RenameEnabled = ParseBool(val, s.RenameEnabled); break;
                case "prefix": s.Prefix = val; break;
                case "space_after_prefix": s.SpaceAfterPrefix = ParseBool(val, s.SpaceAfterPrefix); break;
                case "counter_enabled": s.CounterEnabled = ParseBool(val, s.CounterEnabled); break;
                case "start_counter": s.StartCounter = ParseLong(val, s.StartCounter); break;
                case "zero_fill_enabled": s.ZeroFillEnabled = ParseBool(val, s.ZeroFillEnabled); break;
                case "zero_fill_mode": s.ZeroFillMode = val; break;
                case "zero_fill_digits": s.ZeroFillDigits = ParseInt(val, s.ZeroFillDigits); break;
                case "sdr_enabled": s.SdrEnabled = ParseBool(val, s.SdrEnabled); break;
                case "sdr_suffix_enabled": s.SdrSuffixEnabled = ParseBool(val, s.SdrSuffixEnabled); break;
                case "hdr_pq_enabled": s.HdrPqEnabled = ParseBool(val, s.HdrPqEnabled); break;
                case "hdr_gm_enabled": s.HdrGmEnabled = ParseBool(val, s.HdrGmEnabled); break;
                case "hdr_gm_hf_enabled": s.HdrGmHfEnabled = ParseBool(val, s.HdrGmHfEnabled); break;
                case "jpeg_enabled": s.CodecEnabled["jpeg"] = ParseBool(val, true); break;
                case "jpeg_quality": s.CodecQuality["jpeg"] = ParseInt(val, 95); break;
                case "jpeg_encoder": s.JpegEncoder = val; break;
                case "jpegxl_enabled": s.CodecEnabled["jpegxl"] = ParseBool(val, true); break;
                case "jpegxl_quality": s.CodecQuality["jpegxl"] = ParseInt(val, 90); break;
                case "heic_enabled": s.CodecEnabled["heic"] = ParseBool(val, true); break;
                case "heic_quality": s.CodecQuality["heic"] = ParseInt(val, 85); break;
                case "avif_enabled": s.CodecEnabled["avif"] = ParseBool(val, true); break;
                case "avif_quality": s.CodecQuality["avif"] = ParseInt(val, 85); break;
                case "exr_enabled": s.CodecEnabled["exr"] = ParseBool(val, true); break;
                case "exr_compression": s.ExrCompression = val; break;
                case "exr_dwa_level":
                    if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
                        s.ExrDwaLevel = f;
                    break;
            }
        }
        return s.Normalize();
    }

    private static AppSettings ParseLegacyJson(string json)
    {
        var node = JsonNode.Parse(json)?.AsObject();
        var settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();

        if (node is not null)
        {
            if (node.TryGetPropertyValue("hdr_enabled", out var legacyNode) && legacyNode is not null)
            {
                bool legacyHdr = legacyNode.GetValue<bool>();
                if (!node.ContainsKey("hdr_pq_enabled"))
                    settings.HdrPqEnabled = legacyHdr;
                if (!node.ContainsKey("hdr_gm_enabled"))
                    settings.HdrGmEnabled = legacyHdr;
            }
            if (node.TryGetPropertyValue("gain_map_direction", out var dirNode) && dirNode is not null)
            {
                string dirVal = dirNode.GetValue<string>();
                if (string.Equals(dirVal, "hdr_first", StringComparison.OrdinalIgnoreCase)
                    && !node.ContainsKey("hdr_gm_hf_enabled"))
                {
                    settings.HdrGmHfEnabled = true;
                }
            }
        }
        return settings.Normalize();
    }

    private static string FormatBool(bool v) => v ? "true" : "false";

    private static bool ParseBool(string val, bool fallback) =>
        val.Trim().ToLowerInvariant() switch
        {
            "true" or "1" or "yes" or "on" => true,
            "false" or "0" or "no" or "off" => false,
            _ => fallback,
        };

    private static int ParseInt(string val, int fallback) =>
        int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : fallback;

    private static long ParseLong(string val, long fallback) =>
        long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) ? n : fallback;
}
