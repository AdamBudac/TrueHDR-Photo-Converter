using System.Globalization;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

public static class FileRenamer
{
    public static int ComputeZeroFillDigits(int groupCount, AppSettings settings)
    {
        if (!settings.ZeroFillEnabled)
            return 1;

        bool isManual = string.Equals(settings.ZeroFillMode, "manual", StringComparison.OrdinalIgnoreCase);
        int manualDigits = Math.Clamp(settings.ZeroFillDigits, 1, 99);

        if (groupCount <= 0)
            return isManual ? manualDigits : 1;

        long maxCounter = settings.StartCounter + groupCount - 1;
        int autoDigits = maxCounter.ToString(CultureInfo.InvariantCulture).Length;
        return isManual ? Math.Max(autoDigits, manualDigits) : autoDigits;
    }

    public static string FormatPrefix(AppSettings settings)
    {
        string prefix = settings.Prefix ?? "";
        if (settings.SpaceAfterPrefix
            && prefix.Length > 0
            && !prefix.EndsWith(' ')
            && !prefix.EndsWith('_')
            && !prefix.EndsWith('-'))
        {
            return prefix + " ";
        }
        return prefix;
    }

    /// <summary>
    /// Builds a deterministic, collision-safe copy+rename plan from input files into outputDir.
    /// Original source files are NEVER modified or deleted.
    /// </summary>
    public static List<RenamePlanEntry> BuildRenamePlan(
        IReadOnlyList<ClassifiedFile> files,
        string outputDir,
        AppSettings settings)
    {
        var plan = new List<RenamePlanEntry>(files.Count);
        if (files.Count == 0)
            return plan;

        if (!settings.RenameEnabled)
        {
            foreach (var f in files)
            {
                string target = Path.Combine(outputDir, Path.GetFileName(f.FullPath));
                plan.Add(new RenamePlanEntry(f, target));
            }
            return plan;
        }

        // Group files sharing the same normalized base (e.g. IMG_001.png + IMG_001_HDR.png + IMG_001_BW.png)
        var groups = new List<(string BaseKey, List<ClassifiedFile> Items)>();
        var groupIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var f in files)
        {
            if (!groupIndex.TryGetValue(f.NormalizedBase, out int idx))
            {
                idx = groups.Count;
                groupIndex[f.NormalizedBase] = idx;
                groups.Add((f.NormalizedBase, []));
            }
            groups[idx].Items.Add(f);
        }

        int digits = ComputeZeroFillDigits(groups.Count, settings);
        string formattedPrefix = FormatPrefix(settings);

        for (int g = 0; g < groups.Count; g++)
        {
            long counter = settings.StartCounter + g;
            string counterStr = settings.CounterEnabled
                ? counter.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0')
                : "";

            foreach (var f in groups[g].Items)
            {
                string newBase = $"{formattedPrefix}{counterStr}";
                if (string.IsNullOrWhiteSpace(newBase))
                    newBase = f.NormalizedBase;

                string targetSuffix = FileClassifier.GetTargetSuffix(f, settings.SdrSuffixEnabled);
                string targetName = $"{newBase}{targetSuffix}{f.Extension}";
                plan.Add(new RenamePlanEntry(f, Path.Combine(outputDir, targetName)));
            }
        }
        return plan;
    }

    public static void ExecuteCopyPlan(IReadOnlyList<RenamePlanEntry> plan, bool overwrite, CancellationToken ct = default)
    {
        foreach (var entry in plan)
        {
            ct.ThrowIfCancellationRequested();
            string? dir = Path.GetDirectoryName(entry.TargetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.Copy(entry.Source.FullPath, entry.TargetPath, overwrite);
        }
    }
}
