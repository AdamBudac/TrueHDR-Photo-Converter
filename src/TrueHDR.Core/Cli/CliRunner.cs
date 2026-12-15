using TrueHDR.Core.Models;
using TrueHDR.Core.Services;

namespace TrueHDR.Core.Cli;

public static class CliRunner
{
    public static bool IsCliInvocation(string[] args) =>
        args.Any(a => string.Equals(a, "--cli", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(a, "--version", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(a, "-h", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase));

    public static async Task<int> RunAsync(string[] args, ICodecEngine? engineOverride = null)
    {
        var engine = engineOverride ?? new NativeCodecEngine();

        if (args.Any(a => a is "-h" or "--help"))
        {
            Console.WriteLine("TrueHDR Photo Converter (Windows Native .NET 10 + C++23)");
            Console.WriteLine("Usage: TrueHDRPhotoConverter --cli --input <dir> [--overwrite] [--settings <cfg|json>] [--gm-direction sdr_first|hdr_first|both] [--jpeg-encoder libjpeg-turbo|jpegli] [--sdr-suffix|--no-sdr-suffix]");
            return 0;
        }

        if (args.Any(a => a is "--version"))
        {
            Console.WriteLine($"TrueHDR Photo Converter v{UpdateChecker.AppVersion} | {engine.GetVersion()}");
            return 0;
        }

        string? inputDir = null;
        string? settingsPath = null;
        string? gmDirOverride = null;
        string? jpegEncoderOverride = null;
        bool? sdrSuffixOverride = null;
        bool overwrite = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--input" when i + 1 < args.Length:
                    inputDir = args[++i];
                    break;
                case "--settings" when i + 1 < args.Length:
                    settingsPath = args[++i];
                    break;
                case "--gm-direction" when i + 1 < args.Length:
                    gmDirOverride = args[++i];
                    break;
                case "--jpeg-encoder" when i + 1 < args.Length:
                    jpegEncoderOverride = args[++i];
                    break;
                case "--sdr-suffix":
                    sdrSuffixOverride = true;
                    break;
                case "--no-sdr-suffix":
                    sdrSuffixOverride = false;
                    break;
                case "--overwrite":
                    overwrite = true;
                    break;
            }
        }

        settingsPath ??= SettingsStore.ResolveSettingsPath();
        var settings = SettingsStore.Load(settingsPath);

        if (sdrSuffixOverride.HasValue)
            settings.SdrSuffixEnabled = sdrSuffixOverride.Value;

        if (!string.IsNullOrWhiteSpace(jpegEncoderOverride))
        {
            settings.JpegEncoder = jpegEncoderOverride;
            settings.Normalize();
        }

        if (!string.IsNullOrWhiteSpace(gmDirOverride))
        {
            switch (gmDirOverride.Trim().ToLowerInvariant())
            {
                case "hdr_first":
                    settings.HdrGmEnabled = false;
                    settings.HdrGmHfEnabled = true;
                    break;
                case "both":
                    settings.HdrGmEnabled = true;
                    settings.HdrGmHfEnabled = true;
                    break;
                default:
                    settings.HdrGmEnabled = true;
                    settings.HdrGmHfEnabled = false;
                    break;
            }
            settings.Normalize();
        }

        inputDir ??= settings.LastInputDir;
        if (string.IsNullOrWhiteSpace(inputDir))
        {
            Console.Error.WriteLine("ERROR: --input <dir> is required (or set last_input_dir in settings_data.cfg).");
            return 2;
        }

        var processor = new BatchProcessor(engine);
        var progress = new Progress<ProgressUpdate>(p =>
        {
            if (!string.IsNullOrEmpty(p.CurrentFile))
            {
                int displayOutput = p.CurrentOutput > 0 ? p.CurrentOutput : p.CompletedOutputs;
                string counter = p.TotalOutputs > 0
                    ? $"[{p.Completed}/{p.Total} | {displayOutput}/{p.TotalOutputs}]"
                    : $"[{p.Completed}/{p.Total}]";
                string files = string.IsNullOrEmpty(p.CurrentOutputFile)
                    ? p.CurrentFile
                    : $"{p.CurrentFile} | {p.CurrentOutputFile}";
                Console.WriteLine($"{counter} {p.CurrentStage}: {files}");
            }
        });

        var summary = await processor.RunAsync(inputDir, settings, overwrite, progress);
        Console.WriteLine($"{summary.Headline}: {summary.SucceededOutputs} succeeded " +
                          $"({summary.RecoveredOutputs} recovered), {summary.FailedOutputs} failed " +
                          $"in {summary.Elapsed.TotalSeconds:F2}s");
        foreach (string err in summary.FailureDetails)
            Console.Error.WriteLine("  - " + err);

        return summary.Outcome is ProcessingOutcome.Clean or ProcessingOutcome.Recovered ? 0 : 1;
    }
}
