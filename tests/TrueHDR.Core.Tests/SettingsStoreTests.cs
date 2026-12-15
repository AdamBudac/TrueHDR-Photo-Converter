using TrueHDR.Core.Models;
using TrueHDR.Core.Services;
using Xunit;

namespace TrueHDR.Core.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_CfgRoundTripsAllFieldsIncludingSfAndHfModes()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_settings_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var defaults = new AppSettings();
            Assert.False(defaults.SdrSuffixEnabled);
            Assert.Equal("5.1.1", UpdateChecker.AppVersion);

            string cfgPath = Path.Combine(tmp, SettingsStore.DataCfgFileName);
            var original = new AppSettings
            {
                Prefix = "Session",
                SpaceAfterPrefix = true,
                StartCounter = 5,
                SdrSuffixEnabled = true,
                HdrGmEnabled = true,
                HdrGmHfEnabled = true,
                JpegEncoder = "jpegli",
                ExrCompression = "piz",
                LastInputDir = tmp,
            };
            original.CodecQuality["jpeg"] = 120;  // should clamp to 100
            original.CodecQuality["avif"] = -5;   // should clamp to 0

            Assert.True(original.Clone().SdrSuffixEnabled);

            SettingsStore.Save(original, cfgPath);
            string text = File.ReadAllText(cfgPath);
            Assert.Contains("[Renaming]", text);
            Assert.Contains("[Processing]", text);
            Assert.Contains("sdr_suffix_enabled=true", text);
            Assert.Contains("hdr_gm_hf_enabled=true", text);
            Assert.Contains("jpeg_encoder=jpegli", text);

            var loaded = SettingsStore.Load(cfgPath);
            Assert.Equal("Session", loaded.Prefix);
            Assert.True(loaded.SdrSuffixEnabled);
            Assert.True(loaded.HdrGmEnabled);
            Assert.True(loaded.HdrGmHfEnabled);
            Assert.Equal("jpegli", loaded.JpegEncoder);
            Assert.Equal("piz", loaded.ExrCompression);
            Assert.Equal(100, loaded.CodecQuality["jpeg"]);
            Assert.Equal(0, loaded.CodecQuality["avif"]);
            Assert.Equal(tmp, loaded.LastInputDir);
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void AppPreferencesIni_CreatesAndRoundTripsLanguageAndTheme()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_appini_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            string iniPath = Path.Combine(tmp, SettingsStore.AppIniFileName);
            Assert.False(File.Exists(iniPath));

            // First launch auto-creates settings_app.ini with system defaults
            var initial = SettingsStore.LoadAppPreferences(iniPath, createIfMissing: true);
            Assert.True(File.Exists(iniPath));
            Assert.Equal("system", initial.Language);
            Assert.Equal("system", initial.Theme);

            initial.Language = "sk";
            initial.Theme = "dark";
            SettingsStore.SaveAppPreferences(initial, iniPath);

            var reloaded = SettingsStore.LoadAppPreferences(iniPath);
            Assert.Equal("sk", reloaded.Language);
            Assert.Equal("dark", reloaded.Theme);
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void Load_MigratesLegacyJsonHdrEnabledAndGainMapDirection()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_legacy_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            string path = Path.Combine(tmp, "settings.json");
            File.WriteAllText(path, """{"hdr_enabled": false, "sdr_enabled": true, "gain_map_direction": "hdr_first"}""");
            var loaded = SettingsStore.Load(path);
            Assert.False(loaded.HdrPqEnabled);
            Assert.False(loaded.HdrGmEnabled);
            Assert.True(loaded.HdrGmHfEnabled);
            Assert.True(loaded.SdrEnabled);
            Assert.False(loaded.SdrSuffixEnabled);
            Assert.Equal("libjpeg-turbo", loaded.JpegEncoder);
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }
}
