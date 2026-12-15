namespace TrueHDR.Core.Models;

public enum GainMapDirection
{
    /// <summary>8-bit sRGB SDR base + positive HDR gain map (100% backward compatible).</summary>
    SdrFirst = 0,

    /// <summary>Adobe-style 10/16-bit Rec.2020 PQ HDR base + negative SDR gain map (AVIF/HEIC/JXL).</summary>
    HdrFirst = 1,
}

public enum JpegEncoder
{
    /// <summary>libjpeg-turbo (default; cleanest smooth gradients / minimal banding).</summary>
    LibjpegTurbo = 0,

    /// <summary>google/jpegli (~20-30% smaller files on textured scenes, higher banding risk on smooth gradients).</summary>
    Jpegli = 1,
}

public enum ExrCompression
{
    None = 0,
    Rle = 1,
    Zips = 2,
    Zip = 3,
    Piz = 4,
    Pxr24 = 5,
    B44 = 6,
    B44a = 7,
    Dwaa = 8,
    Dwab = 9,
    Htj2k256 = 10,
    Htj2k32 = 11,
    J2k = 12,
    Lj2k = 13,
}

public static class CodecCatalog
{
    public static readonly string[] AllCodecs = ["jpeg", "jpegxl", "heic", "avif", "exr"];
    public static readonly string[] CodecsWithQuality = ["jpeg", "jpegxl", "heic", "avif"];

    public static readonly IReadOnlyList<(string Key, string DisplayName, JpegEncoder Value)> JpegEncoders =
    [
        ("libjpeg-turbo", "libjpeg-turbo", JpegEncoder.LibjpegTurbo),
        ("jpegli",        "jpegli",        JpegEncoder.Jpegli),
    ];

    public static JpegEncoder ParseJpegEncoder(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return JpegEncoder.LibjpegTurbo;

        return key.Trim().ToLowerInvariant() switch
        {
            "jpegli" => JpegEncoder.Jpegli,
            _ => JpegEncoder.LibjpegTurbo,
        };
    }

    public static string ToJpegEncoderKey(JpegEncoder encoder) => encoder switch
    {
        JpegEncoder.Jpegli => "jpegli",
        _ => "libjpeg-turbo",
    };

    public static readonly IReadOnlyList<(string Key, string DisplayName, ExrCompression Value)> ExrCompressions =
    [
        ("none",     "NONE (Uncompressed)",          ExrCompression.None),
        ("rle",      "RLE (Lossless)",               ExrCompression.Rle),
        ("htj2k32",  "HTJ2K32 (Lossless)",           ExrCompression.Htj2k32),
        ("htj2k256", "HTJ2K256 (Lossless)",          ExrCompression.Htj2k256),
        ("j2k",      "J2K (Lossless JPEG 2000)",     ExrCompression.J2k),
        ("pxr24",    "PXR24 (Lossless 16-bit)",      ExrCompression.Pxr24),
        ("zips",     "ZIPS / ZIP1 (Lossless)",       ExrCompression.Zips),
        ("zip",      "ZIP16 (Lossless)",             ExrCompression.Zip),
        ("piz",      "PIZ (Lossless)",               ExrCompression.Piz),
        ("b44",      "B44 (Lossy)",                  ExrCompression.B44),
        ("b44a",     "B44A (Lossy)",                 ExrCompression.B44a),
        ("dwaa",     "DWAA (Lossy DCT 32)",          ExrCompression.Dwaa),
        ("dwab",     "DWAB (Lossy DCT 256)",         ExrCompression.Dwab),
        ("lj2k",     "LJ2K (Lossy HTJ2K)",           ExrCompression.Lj2k),
    ];

    public static ExrCompression ParseExrCompression(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return ExrCompression.Lj2k;

        string norm = key.Trim().ToLowerInvariant();
        foreach (var item in ExrCompressions)
        {
            if (item.Key == norm)
                return item.Value;
        }
        return ExrCompression.Lj2k;
    }

    public static string ToExrKey(ExrCompression comp)
    {
        foreach (var item in ExrCompressions)
        {
            if (item.Value == comp)
                return item.Key;
        }
        return "lj2k";
    }

    public static int ClampInt(int value, int min, int max) => Math.Clamp(value, min, max);
}
