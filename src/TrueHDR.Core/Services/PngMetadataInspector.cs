using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace TrueHDR.Core.Services;

/// <summary>
/// Structured color-space metadata extracted from PNG header chunks before IDAT.
/// </summary>
public sealed record PngColorInfo(
    bool? IsHdr,
    byte? CicpPrimaries,
    byte? CicpTransfer,
    byte? IccCicpPrimaries,
    byte? IccCicpTransfer,
    bool HasHdrMasteringChunk,
    bool HasSrgbChunk,
    string? IccProfileName)
{
    public static readonly PngColorInfo Empty = new(null, null, null, null, null, false, false, null);

    public byte? EffectivePrimaries => CicpPrimaries ?? IccCicpPrimaries;
    public byte? EffectiveTransfer => CicpTransfer ?? IccCicpTransfer;

    /// <summary>
    /// Returns an informational notice when the PNG carries a non-canonical color space
    /// that <c>TrueHDRCore.dll</c> automatically normalizes (e.g. Display P3 / Adobe RGB / ProPhoto SDR -&gt; sRGB,
    /// or HLG / Display P3 PQ / BT.709 PQ HDR -&gt; Rec.2020 PQ), or <c>null</c> when already canonical or untagged.
    /// </summary>
    public string? GetNormalizationNotice(bool effectiveIsHdr)
    {
        if (effectiveIsHdr)
        {
            if (EffectiveTransfer == 18)
            {
                string primName = EffectivePrimaries switch
                {
                    9 or null => "Rec.2020",
                    12 => "Display P3",
                    1 => "BT.709",
                    byte p => $"CICP primaries={p}",
                };
                return $"HLG ({primName}) -> normalized to Rec.2020 PQ";
            }

            if (EffectiveTransfer == 16 && EffectivePrimaries is byte hdrPrim && hdrPrim is not 9 and not 2 and not 0)
            {
                string primName = hdrPrim switch
                {
                    12 => "Display P3",
                    1 => "BT.709",
                    _ => $"CICP primaries={hdrPrim}",
                };
                return $"{primName} PQ -> normalized to Rec.2020 PQ";
            }

            if (EffectiveTransfer is null && !string.IsNullOrWhiteSpace(IccProfileName))
            {
                if (PngMetadataInspector.IsHlgProfileName(IccProfileName))
                    return $"ICC '{IccProfileName}' (HLG) -> normalized to Rec.2020 PQ";
                if (PngMetadataInspector.IsNonRec2020HdrProfileName(IccProfileName))
                    return $"ICC '{IccProfileName}' -> normalized to Rec.2020 PQ";
            }

            return null;
        }

        // SDR path: canonical target is sRGB (CICP primaries=1, transfer=13)
        if (EffectivePrimaries is byte sdrPrim && sdrPrim is not 1 and not 2 and not 0)
        {
            string primName = sdrPrim switch
            {
                12 => "Display P3",
                9 => "Rec.2020",
                _ => $"CICP primaries={sdrPrim}",
            };
            return $"{primName} SDR -> normalized to sRGB";
        }

        if (EffectivePrimaries is null && !HasSrgbChunk && !string.IsNullOrWhiteSpace(IccProfileName)
            && PngMetadataInspector.IsNonSrgbSdrProfileName(IccProfileName))
        {
            return $"ICC '{IccProfileName}' -> normalized to sRGB";
        }

        return null;
    }
}

/// <summary>
/// Fast header-only PNG metadata inspector (reads chunks before IDAT/IEND without decoding pixels).
/// Detects HDR (PQ / HLG) vs SDR color signaling per PNG 3rd Edition &amp; ICC v4.4 specifications:
///   1. PNG cICP chunk (authoritative: transfer 16=PQ, 18=HLG vs SDR transfers 1/4/5/6/13)
///   2. Embedded ICC v4.4 'cicp' tag inside iCCP chunk
///   3. PNG HDR mastering chunks (cLLI / mDCV)
///   4. iCCP profile name hints (PQ / 2084 / PeQ / HLG / BT.2100 vs sRGB / Display P3 / Adobe RGB / Rec.709)
///   5. PNG sRGB chunk
/// Returns null when the file does not exist or carries no conclusive color-space metadata,
/// allowing callers to fall back to filename suffix heuristics.
/// </summary>
public static partial class PngMetadataInspector
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private const int MaxMetadataChunkBytes = 4 * 1024 * 1024;

    [GeneratedRegex(@"(?:^|[\s_\-\.])(PQ|ST\s*2084|2084|PeQ|HLG|BT\.?2100|Rec\.?\s*2100|HDR)(?:$|[\s_\-\.])", RegexOptions.IgnoreCase)]
    private static partial Regex HdrProfileNameRegex();

    [GeneratedRegex(@"(?:sRGB|Display[\s_\-]?P3|Adobe[\s_\-]?RGB|ProPhoto|Rec\.?\s*709|BT\.?709)", RegexOptions.IgnoreCase)]
    private static partial Regex SdrProfileNameRegex();

    [GeneratedRegex(@"(?:^|[\s_\-\.])HLG(?:$|[\s_\-\.])", RegexOptions.IgnoreCase)]
    private static partial Regex HlgProfileNameRegex();

    [GeneratedRegex(@"(?:Display[\s_\-]?P3|DCI[\s_\-]?P3|Adobe[\s_\-]?RGB|ProPhoto|Apple[\s_\-]?RGB|Wide[\s_\-]?Gamut|Rec\.?\s*2020|BT\.?2020)", RegexOptions.IgnoreCase)]
    private static partial Regex NonSrgbProfileNameRegex();

    [GeneratedRegex(@"(?:Display[\s_\-]?P3|DCI[\s_\-]?P3|Rec\.?\s*709|BT\.?709)", RegexOptions.IgnoreCase)]
    private static partial Regex NonRec2020ProfileNameRegex();

    [GeneratedRegex(@"(?:2020|2100|RGB_D65_202)", RegexOptions.IgnoreCase)]
    private static partial Regex Rec2020ProfileNameRegex();

    internal static bool IsHlgProfileName(string name) => HlgProfileNameRegex().IsMatch(name);

    internal static bool IsNonRec2020HdrProfileName(string name) =>
        NonRec2020ProfileNameRegex().IsMatch(name) && !Rec2020ProfileNameRegex().IsMatch(name);

    internal static bool IsNonSrgbSdrProfileName(string name) =>
        NonSrgbProfileNameRegex().IsMatch(name)
        && !name.Contains("sRGB", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Inspects real PNG header metadata to determine whether the file is HDR (<c>true</c>),
    /// SDR (<c>false</c>), or lacks conclusive color-space metadata (<c>null</c>).
    /// </summary>
    public static bool? TryDetectHdr(string filePath) => InspectColorInfo(filePath).IsHdr;

    /// <summary>
    /// Inspects PNG header chunks before IDAT and returns structured color-space details
    /// (CICP primaries/transfer, embedded ICC CICP, HDR mastering chunks, sRGB chunk, ICC profile name).
    /// </summary>
    public static PngColorInfo InspectColorInfo(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return PngColorInfo.Empty;

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> sig = stackalloc byte[8];
            if (fs.Read(sig) != 8 || !sig.SequenceEqual(PngSignature))
                return PngColorInfo.Empty;

            bool? cicpHdr = null;
            byte? cicpPrimaries = null;
            byte? cicpTransfer = null;
            bool? iccpCicpHdr = null;
            byte? iccpCicpPrimaries = null;
            byte? iccpCicpTransfer = null;
            bool? iccpNameHdr = null;
            string? iccProfileName = null;
            bool hasHdrMasteringChunk = false;
            bool hasSrgbChunk = false;

            PngColorInfo BuildInfo() => new(
                IsHdr: Resolve(cicpHdr, iccpCicpHdr, hasHdrMasteringChunk, iccpNameHdr, hasSrgbChunk),
                CicpPrimaries: cicpPrimaries,
                CicpTransfer: cicpTransfer,
                IccCicpPrimaries: iccpCicpPrimaries,
                IccCicpTransfer: iccpCicpTransfer,
                HasHdrMasteringChunk: hasHdrMasteringChunk,
                HasSrgbChunk: hasSrgbChunk,
                IccProfileName: iccProfileName);

            Span<byte> chunkHeader = stackalloc byte[8];
            while (fs.Read(chunkHeader) == 8)
            {
                uint rawLen = BinaryPrimitives.ReadUInt32BigEndian(chunkHeader[..4]);
                uint type = BinaryPrimitives.ReadUInt32BigEndian(chunkHeader[4..8]);

                // Stop immediately at first image data or end chunk
                if (type is 0x49444154u /* IDAT */ or 0x49454E44u /* IEND */)
                    break;

                if (rawLen > MaxMetadataChunkBytes)
                {
                    if (!TrySkip(fs, (long)rawLen + 4))
                        break;
                    continue;
                }

                int len = (int)rawLen;
                switch (type)
                {
                    case 0x63494350u: // cICP (PNG 3rd Edition Coding-independent Code Points)
                    {
                        byte[]? data = ReadChunkPayload(fs, len);
                        if (data is null) return BuildInfo();
                        if (data.Length >= 4)
                        {
                            cicpPrimaries = data[0];
                            cicpTransfer = data[1];
                            cicpHdr = ClassifyCicpTransfer(data[1]);
                        }
                        break;
                    }
                    case 0x634C4C49u: // cLLI (Content Light Level Info - HDR only)
                    {
                        if (!TrySkip(fs, (long)len + 4))
                            return BuildInfo();
                        if (len >= 8)
                            hasHdrMasteringChunk = true;
                        break;
                    }
                    case 0x6D444356u: // mDCV (Mastering Display Color Volume - HDR only)
                    {
                        if (!TrySkip(fs, (long)len + 4))
                            return BuildInfo();
                        if (len >= 24)
                            hasHdrMasteringChunk = true;
                        break;
                    }
                    case 0x73524742u: // sRGB
                    {
                        if (!TrySkip(fs, (long)len + 4))
                            return BuildInfo();
                        hasSrgbChunk = true;
                        break;
                    }
                    case 0x69434350u: // iCCP (Embedded ICC profile)
                    {
                        byte[]? data = ReadChunkPayload(fs, len);
                        if (data is null) return BuildInfo();
                        InspectIccpChunk(data, ref iccpCicpHdr, ref iccpCicpPrimaries, ref iccpCicpTransfer, ref iccpNameHdr, ref iccProfileName);
                        break;
                    }
                    default:
                    {
                        if (!TrySkip(fs, (long)len + 4))
                            return BuildInfo();
                        break;
                    }
                }
            }

            return BuildInfo();
        }
        catch
        {
            return PngColorInfo.Empty;
        }
    }

    private static bool? Resolve(
        bool? cicpHdr,
        bool? iccpCicpHdr,
        bool hasHdrMasteringChunk,
        bool? iccpNameHdr,
        bool hasSrgbChunk)
    {
        if (cicpHdr.HasValue) return cicpHdr.Value;
        if (iccpCicpHdr.HasValue) return iccpCicpHdr.Value;
        if (hasHdrMasteringChunk) return true;
        if (iccpNameHdr.HasValue) return iccpNameHdr.Value;
        if (hasSrgbChunk) return false;
        return null;
    }

    private static bool? ClassifyCicpTransfer(byte transferCharacteristics) => transferCharacteristics switch
    {
        16 => true,  // SMPTE ST 2084 (PQ)
        18 => true,  // ARIB STD-B67 (HLG)
        1 or 4 or 5 or 6 or 13 => false, // Explicit SDR transfers (BT.709, Gamma 2.2/2.8, BT.601, sRGB)
        _ => null,
    };

    private static void InspectIccpChunk(
        byte[] data,
        ref bool? iccpCicpHdr,
        ref byte? iccpCicpPrimaries,
        ref byte? iccpCicpTransfer,
        ref bool? iccpNameHdr,
        ref string? iccProfileName)
    {
        int nulIdx = Array.IndexOf(data, (byte)0);
        if (nulIdx < 0 || nulIdx + 2 >= data.Length)
            return;

        string profileName = Encoding.Latin1.GetString(data, 0, nulIdx);
        if (string.IsNullOrWhiteSpace(iccProfileName) && !string.IsNullOrWhiteSpace(profileName))
            iccProfileName = profileName;
        iccpNameHdr ??= ClassifyProfileName(profileName);

        // Compression method 0 = zlib deflate
        if (data[nulIdx + 1] != 0)
            return;

        try
        {
            using var compressed = new MemoryStream(data, nulIdx + 2, data.Length - nulIdx - 2, writable: false);
            using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
            using var decompressed = new MemoryStream();
            byte[] buffer = new byte[4096];
            int total = 0;
            int read;
            while ((read = zlib.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxMetadataChunkBytes)
                    return;
                decompressed.Write(buffer, 0, read);
            }

            byte[] icc = decompressed.ToArray();
            if (TryReadIccCicpTag(icc, out byte primaries, out byte transfer))
            {
                iccpCicpPrimaries = primaries;
                iccpCicpTransfer = transfer;
                bool? embeddedCicp = ClassifyCicpTransfer(transfer);
                if (embeddedCicp.HasValue)
                    iccpCicpHdr = embeddedCicp.Value;
            }
        }
        catch
        {
            // Ignore malformed zlib ICC payloads; profile name check already ran
        }
    }

    private static bool TryReadIccCicpTag(byte[] icc, out byte primaries, out byte transfer)
    {
        primaries = 0;
        transfer = 0;
        if (icc.Length < 132)
            return false;

        uint tagCount = BinaryPrimitives.ReadUInt32BigEndian(icc.AsSpan(128, 4));
        if (tagCount == 0 || tagCount > 256)
            return false;

        for (int i = 0; i < tagCount; i++)
        {
            int entryPos = 132 + i * 12;
            if (entryPos + 12 > icc.Length)
                break;

            uint sig = BinaryPrimitives.ReadUInt32BigEndian(icc.AsSpan(entryPos, 4));
            if (sig != 0x63696370u) // 'cicp'
                continue;

            uint offset = BinaryPrimitives.ReadUInt32BigEndian(icc.AsSpan(entryPos + 4, 4));
            uint size = BinaryPrimitives.ReadUInt32BigEndian(icc.AsSpan(entryPos + 8, 4));
            if (size >= 12 && offset <= (uint)icc.Length - 12)
            {
                int off = (int)offset;
                uint tagType = BinaryPrimitives.ReadUInt32BigEndian(icc.AsSpan(off, 4));
                if (tagType == 0x63696370u) // 'cicp' type -> [8]=primaries, [9]=transfer, [10]=matrix, [11]=fullRange
                {
                    primaries = icc[off + 8];
                    transfer = icc[off + 9];
                    return true;
                }
            }
        }
        return false;
    }

    private static bool? ClassifyProfileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        if (HdrProfileNameRegex().IsMatch(name))
            return true;
        if (SdrProfileNameRegex().IsMatch(name))
            return false;
        return null;
    }

    private static byte[]? ReadChunkPayload(FileStream fs, int len)
    {
        byte[] data = new byte[len];
        int read = 0;
        while (read < len)
        {
            int n = fs.Read(data, read, len - read);
            if (n <= 0)
                return null;
            read += n;
        }
        // Skip 4-byte chunk CRC
        TrySkip(fs, 4);
        return data;
    }

    private static bool TrySkip(FileStream fs, long bytes)
    {
        if (bytes < 0 || fs.Position + bytes > fs.Length)
            return false;
        fs.Seek(bytes, SeekOrigin.Current);
        return true;
    }
}
