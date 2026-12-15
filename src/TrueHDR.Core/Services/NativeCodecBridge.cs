using System.Runtime.InteropServices;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

public interface ICodecEngine
{
    string GetVersion();
    uint GetCapabilities();
    bool IsAvailable();

    void EncodeSdrJpeg(string inputPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo);
    void EncodeSdrAvif(string inputPng, string outputAvif, int quality);
    void EncodeSdrHeic(string inputPng, string outputHeic, int quality);
    void EncodeSdrJxl(string inputPng, string outputJxl, int quality);

    void EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality);
    void EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality);
    void EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality);

    void EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo);
    void EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, GainMapDirection direction);
    void EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, GainMapDirection direction);
    void EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, GainMapDirection direction);

    void EncodeHdrExr(string inputHdrPng, string outputExr, ExrCompression compression, float dwaLevel);
}

internal static partial class TrueHdrNative
{
    private const string DllName = "TrueHDRCore";

    [LibraryImport(DllName, EntryPoint = "truehdr_get_version")]
    internal static partial nint GetVersionPtr();

    [LibraryImport(DllName, EntryPoint = "truehdr_get_capabilities")]
    internal static partial uint GetCapabilities();

    [LibraryImport(DllName, EntryPoint = "truehdr_get_last_error")]
    internal static partial nint GetLastErrorPtr();

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_sdr_jpeg_ex", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeSdrJpeg(string inputPng, string outputJpg, int quality, int jpegEncoder);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_sdr_avif", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeSdrAvif(string inputPng, string outputAvif, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_sdr_heic", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeSdrHeic(string inputPng, string outputHeic, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_sdr_jxl", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeSdrJxl(string inputPng, string outputJxl, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_pq_avif", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_pq_heic", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_pq_jxl", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_gm_jpeg_ex", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, int jpegEncoder);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_gm_avif", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, int direction);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_gm_heic", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, int direction);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_gm_jxl", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, int direction);

    [LibraryImport(DllName, EntryPoint = "truehdr_encode_hdr_exr", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int EncodeHdrExr(string inputHdrPng, string outputExr, int compression, float dwaLevel);

    [LibraryImport(DllName, EntryPoint = "truehdr_write_png_rgb8", StringMarshalling = StringMarshalling.Utf8)]
    internal static unsafe partial int WritePngRgb8(string outputPng, uint width, uint height, byte* rgbData);

    [LibraryImport(DllName, EntryPoint = "truehdr_write_png_rgb16", StringMarshalling = StringMarshalling.Utf8)]
    internal static unsafe partial int WritePngRgb16(string outputPng, uint width, uint height, ushort* rgbData);
}

public sealed class NativeCodecEngine : ICodecEngine
{
    public string GetVersion()
    {
        nint ptr = TrueHdrNative.GetVersionPtr();
        return Marshal.PtrToStringUTF8(ptr) ?? "TrueHDRCore (unknown)";
    }

    public uint GetCapabilities() => TrueHdrNative.GetCapabilities();

    public bool IsAvailable()
    {
        try
        {
            return GetCapabilities() != 0;
        }
        catch
        {
            return false;
        }
    }

    private static void ThrowIfFailed(int status, string operation)
    {
        if (status == 0) return;
        string detail = Marshal.PtrToStringUTF8(TrueHdrNative.GetLastErrorPtr()) ?? $"status={status}";
        throw new InvalidOperationException($"Native {operation} failed (code {status}): {detail}");
    }

    public void EncodeSdrJpeg(string inputPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) =>
        ThrowIfFailed(TrueHdrNative.EncodeSdrJpeg(inputPng, outputJpg, quality, (int)encoder), "SDR JPEG");

    public void EncodeSdrAvif(string inputPng, string outputAvif, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeSdrAvif(inputPng, outputAvif, quality), "SDR AVIF");

    public void EncodeSdrHeic(string inputPng, string outputHeic, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeSdrHeic(inputPng, outputHeic, quality), "SDR HEIC");

    public void EncodeSdrJxl(string inputPng, string outputJxl, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeSdrJxl(inputPng, outputJxl, quality), "SDR JXL");

    public void EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrPqAvif(inputHdrPng, outputAvif, quality), "HDR-PQ AVIF");

    public void EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrPqHeic(inputHdrPng, outputHeic, quality), "HDR-PQ HEIC");

    public void EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrPqJxl(inputHdrPng, outputJxl, quality), "HDR-PQ JXL");

    public void EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrGmJpeg(inputHdrPng, inputSdrPng, outputJpg, quality, (int)encoder), "HDR-GM JPEG");

    public void EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, GainMapDirection direction) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrGmAvif(inputHdrPng, inputSdrPng, outputAvif, quality, (int)direction), "HDR-GM AVIF");

    public void EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, GainMapDirection direction) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrGmHeic(inputHdrPng, inputSdrPng, outputHeic, quality, (int)direction), "HDR-GM HEIC");

    public void EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, GainMapDirection direction) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrGmJxl(inputHdrPng, inputSdrPng, outputJxl, quality, (int)direction), "HDR-GM JXL");

    public void EncodeHdrExr(string inputHdrPng, string outputExr, ExrCompression compression, float dwaLevel) =>
        ThrowIfFailed(TrueHdrNative.EncodeHdrExr(inputHdrPng, outputExr, (int)compression, dwaLevel), "HDR EXR");

    public static unsafe void WriteSyntheticPngRgb8(string outputPng, uint width, uint height, ReadOnlySpan<byte> rgb)
    {
        fixed (byte* ptr = rgb)
        {
            ThrowIfFailed(TrueHdrNative.WritePngRgb8(outputPng, width, height, ptr), "WritePngRgb8");
        }
    }

    public static unsafe void WriteSyntheticPngRgb16(string outputPng, uint width, uint height, ReadOnlySpan<ushort> rgb)
    {
        fixed (ushort* ptr = rgb)
        {
            ThrowIfFailed(TrueHdrNative.WritePngRgb16(outputPng, width, height, ptr), "WritePngRgb16");
        }
    }
}
