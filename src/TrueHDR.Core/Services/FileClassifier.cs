using System.Text.RegularExpressions;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

/// <summary>
/// Classifies SDR, HDR, and BW PNG photographic inputs (.png)
/// and normalizes base stems identically to the Python reference implementation.
/// </summary>
public static partial class FileClassifier
{
    [GeneratedRegex(@"^(.*?)(?:[_\-\s]HDR)[_\-\s]BW$", RegexOptions.IgnoreCase)]
    private static partial Regex HdrBwRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]BW)[_\-\s]HDR$", RegexOptions.IgnoreCase)]
    private static partial Regex BwHdrRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]SDR)[_\-\s]BW$", RegexOptions.IgnoreCase)]
    private static partial Regex SdrBwRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]BW)[_\-\s]SDR$", RegexOptions.IgnoreCase)]
    private static partial Regex BwSdrRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]HDR)$", RegexOptions.IgnoreCase)]
    private static partial Regex HdrOnlyRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]SDR)$", RegexOptions.IgnoreCase)]
    private static partial Regex SdrOnlyRegex();

    [GeneratedRegex(@"^(.*?)(?:[_\-\s]BW)$", RegexOptions.IgnoreCase)]
    private static partial Regex BwOnlyRegex();

    public static ClassifiedFile Classify(string filePath)
    {
        string stem = Path.GetFileNameWithoutExtension(filePath);
        string ext = Path.GetExtension(filePath).ToLowerInvariant();

        // 1. Parse filename suffix hints (Color vs Black & White, plus _HDR / _SDR normalization)
        string baseIfHdr = stem;
        string baseIfSdr = stem;
        bool filenameIsHdr = false;
        bool isBw = false;

        Match m;
        if ((m = HdrBwRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfHdr = m.Groups[1].Value;
            filenameIsHdr = true;
            isBw = true;
            if ((m = BwOnlyRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
                baseIfSdr = m.Groups[1].Value;
        }
        else if ((m = BwHdrRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfHdr = m.Groups[1].Value;
            filenameIsHdr = true;
            isBw = true;
        }
        else if ((m = SdrBwRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfSdr = m.Groups[1].Value;
            isBw = true;
            if ((m = BwOnlyRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
                baseIfHdr = m.Groups[1].Value;
        }
        else if ((m = BwSdrRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfSdr = m.Groups[1].Value;
            isBw = true;
        }
        else if ((m = HdrOnlyRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfHdr = m.Groups[1].Value;
            filenameIsHdr = true;
        }
        else if ((m = SdrOnlyRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfSdr = m.Groups[1].Value;
        }
        else if ((m = BwOnlyRegex().Match(stem)).Success && m.Groups[1].Value.Length > 0)
        {
            baseIfHdr = m.Groups[1].Value;
            baseIfSdr = m.Groups[1].Value;
            isBw = true;
        }

        // 2. Real PNG metadata takes priority (cICP PQ/HLG, ICC cicp/PQ/HLG, cLLI/mDCV vs sRGB/SDR);
        //    when metadata is absent or file is synthetic/non-existent, fall back to filename _HDR suffix.
        bool? metadataIsHdr = string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase)
            ? PngMetadataInspector.TryDetectHdr(filePath)
            : null;
        bool isHdr = metadataIsHdr ?? filenameIsHdr;

        // Keep Color / Black & White sorting intact and prevent rename collisions if a file named *_HDR.png
        // is actually SDR according to real metadata (do not strip _HDR from an SDR file's base name),
        // or symmetrically if a file named *_SDR.png is actually HDR according to real metadata.
        string normalizedBase = isHdr ? baseIfHdr : baseIfSdr;
        string suffix = (isBw, isHdr) switch
        {
            (true, true) => "_BW_HDR",
            (false, true) => "_HDR",
            (true, false) => "_BW",
            _ => "",
        };

        return new ClassifiedFile(filePath, normalizedBase, IsHdr: isHdr, IsBw: isBw, Suffix: suffix, Extension: ext);
    }

    public static bool IsSupportedInput(string filePath)
    {
        return string.Equals(Path.GetExtension(filePath), ".png", StringComparison.OrdinalIgnoreCase);
    }

    public static List<ClassifiedFile> DiscoverAndClassify(string inputDir)
    {
        if (!Directory.Exists(inputDir))
            return [];

        return Directory.EnumerateFiles(inputDir, "*.*", SearchOption.TopDirectoryOnly)
            .Where(IsSupportedInput)
            .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
            .Select(Classify)
            .ToList();
    }

    /// <summary>
    /// Returns the canonical target filename suffix for a classified photo,
    /// placing "_BW" before "_HDR" or optional "_SDR".
    /// </summary>
    public static string GetTargetSuffix(ClassifiedFile file, bool addSdrSuffix)
    {
        if (file.IsHdr)
            return file.IsBw ? "_BW_HDR" : "_HDR";

        return (file.IsBw, addSdrSuffix) switch
        {
            (true, true) => "_BW_SDR",
            (false, true) => "_SDR",
            (true, false) => "_BW",
            (false, false) => "",
        };
    }

    /// <summary>
    /// Computes SDR output file path stem. When <paramref name="addSdrSuffix"/> is true,
    /// places "_BW" before "_SDR" idempotently (never producing "_SDR_SDR").
    /// When false, preserves the input PNG's existing filename stem.
    /// </summary>
    public static string SdrOutputStem(string sdrFilePath, bool addSdrSuffix)
    {
        string dir = Path.GetDirectoryName(sdrFilePath) ?? "";
        if (!addSdrSuffix)
            return Path.Combine(dir, Path.GetFileNameWithoutExtension(sdrFilePath));

        var info = Classify(sdrFilePath);
        string bw = info.IsBw ? "_BW" : "";
        return Path.Combine(dir, $"{info.NormalizedBase}{bw}_SDR");
    }

    /// <summary>
    /// Computes HDR output file path stem placing "_BW" before variant tag ("HDR-PQ", "HDR-GM", "HDR"),
    /// matching the Python spec, e.g. "Photo 01_BW_HDR.png" -> "Photo 01_BW_HDR-GM".
    /// </summary>
    public static string HdrOutputStem(string hdrFilePath, string variantTag)
    {
        string dir = Path.GetDirectoryName(hdrFilePath) ?? "";
        var info = Classify(hdrFilePath);
        string bw = info.IsBw ? "_BW" : "";
        return Path.Combine(dir, $"{info.NormalizedBase}{bw}_{variantTag}");
    }

    /// <summary>
    /// Finds a matching paired SDR PNG in the same directory for an HDR PNG (matching base + BW flag).
    /// </summary>
    public static string? FindPairedSdrPng(string hdrPngPath, IEnumerable<string> candidatePngs)
    {
        var hdr = Classify(hdrPngPath);
        foreach (string cand in candidatePngs)
        {
            if (string.Equals(cand, hdrPngPath, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!cand.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                continue;

            var c = Classify(cand);
            if (!c.IsHdr
                && c.IsBw == hdr.IsBw
                && string.Equals(c.NormalizedBase, hdr.NormalizedBase, StringComparison.OrdinalIgnoreCase))
            {
                return cand;
            }
        }
        return null;
    }
}
