using System.Text.Json.Serialization;

namespace TrueHDR.Core.Models;

/// <summary>
/// Application-level UI preferences persisted in <c>settings_app.ini</c>.
/// </summary>
public sealed class AppPreferences
{
    /// <summary>"system" (auto SK/CZ/EN fallback), "en", "sk", or "cs".</summary>
    public string Language { get; set; } = "system";

    /// <summary>"system", "light", or "dark".</summary>
    public string Theme { get; set; } = "system";

    public AppPreferences Normalize()
    {
        Language = Language?.Trim().ToLowerInvariant() switch
        {
            "en" => "en",
            "sk" => "sk",
            "cs" or "cz" => "cs",
            _ => "system",
        };
        Theme = Theme?.Trim().ToLowerInvariant() switch
        {
            "light" => "light",
            "dark" => "dark",
            _ => "system",
        };
        return this;
    }
}

/// <summary>
/// Converter configuration persisted in <c>settings_data.cfg</c>.
/// </summary>
public sealed class AppSettings
{
    public const long MaxStartCounter = 999_999_999_999L;

    [JsonPropertyName("rename_enabled")]
    public bool RenameEnabled { get; set; } = true;

    [JsonPropertyName("prefix")]
    public string Prefix { get; set; } = "Image";

    [JsonPropertyName("space_after_prefix")]
    public bool SpaceAfterPrefix { get; set; } = true;

    [JsonPropertyName("counter_enabled")]
    public bool CounterEnabled { get; set; } = true;

    [JsonPropertyName("start_counter")]
    public long StartCounter { get; set; } = 1;

    [JsonPropertyName("zero_fill_enabled")]
    public bool ZeroFillEnabled { get; set; } = true;

    [JsonPropertyName("zero_fill_mode")]
    public string ZeroFillMode { get; set; } = "auto";

    [JsonPropertyName("zero_fill_digits")]
    public int ZeroFillDigits { get; set; } = 1;

    [JsonPropertyName("sdr_enabled")]
    public bool SdrEnabled { get; set; } = true;

    /// <summary>Append _SDR suffix to SDR photo filenames (e.g. Image 1_SDR.jpg, Image 1_BW_SDR.jpg).</summary>
    [JsonPropertyName("sdr_suffix_enabled")]
    public bool SdrSuffixEnabled { get; set; } = false;

    [JsonPropertyName("hdr_pq_enabled")]
    public bool HdrPqEnabled { get; set; } = true;

    /// <summary>HDR GainMap SDR-first (_HDR-GM-SF) for JPEG, AVIF, HEIC, and JXL.</summary>
    [JsonPropertyName("hdr_gm_enabled")]
    public bool HdrGmEnabled { get; set; } = true;

    /// <summary>HDR PQ + GainMap HDR-first (_HDR-GM-HF, Adobe-style) for AVIF, HEIC, and JXL.</summary>
    [JsonPropertyName("hdr_gm_hf_enabled")]
    public bool HdrGmHfEnabled { get; set; } = false;

    [JsonPropertyName("last_input_dir")]
    public string? LastInputDir { get; set; }

    [JsonPropertyName("codec_enabled")]
    public Dictionary<string, bool> CodecEnabled { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jpeg"] = true,
        ["jpegxl"] = true,
        ["heic"] = true,
        ["avif"] = true,
        ["exr"] = true,
    };

    [JsonPropertyName("codec_quality")]
    public Dictionary<string, int> CodecQuality { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jpeg"] = 95,
        ["jpegxl"] = 90,
        ["heic"] = 85,
        ["avif"] = 85,
    };

    [JsonPropertyName("jpeg_encoder")]
    public string JpegEncoder { get; set; } = "libjpeg-turbo";

    [JsonPropertyName("exr_compression")]
    public string ExrCompression { get; set; } = "lj2k";

    [JsonPropertyName("exr_dwa_level")]
    public float ExrDwaLevel { get; set; } = 45.0f;

    public bool IsCodecEnabled(string key) =>
        CodecEnabled.TryGetValue(key, out bool enabled) && enabled;

    public int GetQuality(string key, int fallback = 90) =>
        CodecQuality.TryGetValue(key, out int q) ? Math.Clamp(q, 0, 100) : fallback;

    public AppSettings Normalize()
    {
        if (string.IsNullOrEmpty(Prefix)) Prefix = "Image";
        StartCounter = Math.Clamp(StartCounter, 0L, MaxStartCounter);
        ZeroFillMode = string.Equals(ZeroFillMode, "manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "auto";
        ZeroFillDigits = Math.Clamp(ZeroFillDigits, 1, 99);
        JpegEncoder = CodecCatalog.ToJpegEncoderKey(CodecCatalog.ParseJpegEncoder(JpegEncoder));
        ExrCompression = CodecCatalog.ToExrKey(CodecCatalog.ParseExrCompression(ExrCompression));
        ExrDwaLevel = Math.Clamp(ExrDwaLevel, 1.0f, 200.0f);

        var enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (string c in CodecCatalog.AllCodecs)
        {
            enabled[c] = CodecEnabled.TryGetValue(c, out bool v) ? v : true;
        }
        CodecEnabled = enabled;

        var defaults = new Dictionary<string, int>
        {
            ["jpeg"] = 95, ["jpegxl"] = 90, ["heic"] = 85, ["avif"] = 85
        };
        var quality = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string c in CodecCatalog.CodecsWithQuality)
        {
            int v = CodecQuality.TryGetValue(c, out int raw) ? raw : defaults[c];
            quality[c] = Math.Clamp(v, 0, 100);
        }
        CodecQuality = quality;
        return this;
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            RenameEnabled = RenameEnabled,
            Prefix = Prefix,
            SpaceAfterPrefix = SpaceAfterPrefix,
            CounterEnabled = CounterEnabled,
            StartCounter = StartCounter,
            ZeroFillEnabled = ZeroFillEnabled,
            ZeroFillMode = ZeroFillMode,
            ZeroFillDigits = ZeroFillDigits,
            SdrEnabled = SdrEnabled,
            SdrSuffixEnabled = SdrSuffixEnabled,
            HdrPqEnabled = HdrPqEnabled,
            HdrGmEnabled = HdrGmEnabled,
            HdrGmHfEnabled = HdrGmHfEnabled,
            LastInputDir = LastInputDir,
            CodecEnabled = new Dictionary<string, bool>(CodecEnabled, StringComparer.OrdinalIgnoreCase),
            CodecQuality = new Dictionary<string, int>(CodecQuality, StringComparer.OrdinalIgnoreCase),
            JpegEncoder = JpegEncoder,
            ExrCompression = ExrCompression,
            ExrDwaLevel = ExrDwaLevel,
        }.Normalize();
    }
}
