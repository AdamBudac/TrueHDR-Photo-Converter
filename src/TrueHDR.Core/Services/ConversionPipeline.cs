using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

public sealed class ConversionPipeline
{
    public const int MaxAttempts = 2;

    private readonly ICodecEngine _engine;

    public ConversionPipeline(ICodecEngine engine)
    {
        _engine = engine;
    }

    public static int CountExpectedOutputs(string kind, AppSettings settings)
    {
        int count = 0;
        if (string.Equals(kind, "SDR", StringComparison.OrdinalIgnoreCase))
        {
            if (settings.IsCodecEnabled("jpeg")) count++;
            if (settings.IsCodecEnabled("jpegxl")) count++;
            if (settings.IsCodecEnabled("heic")) count++;
            if (settings.IsCodecEnabled("avif")) count++;
            return count;
        }

        if (string.Equals(kind, "HDR", StringComparison.OrdinalIgnoreCase))
        {
            if (settings.HdrPqEnabled)
            {
                if (settings.IsCodecEnabled("jpegxl")) count++;
                if (settings.IsCodecEnabled("heic")) count++;
                if (settings.IsCodecEnabled("avif")) count++;
            }
            if (settings.HdrGmEnabled)
            {
                if (settings.IsCodecEnabled("jpeg")) count++;
                if (settings.IsCodecEnabled("jpegxl")) count++;
                if (settings.IsCodecEnabled("heic")) count++;
                if (settings.IsCodecEnabled("avif")) count++;
            }
            if (settings.HdrGmHfEnabled)
            {
                if (settings.IsCodecEnabled("jpegxl")) count++;
                if (settings.IsCodecEnabled("heic")) count++;
                if (settings.IsCodecEnabled("avif")) count++;
            }
            if (settings.IsCodecEnabled("exr")) count++;
        }

        return count;
    }

    public ImageConversionResult ConvertSdr(
        string pngPath,
        AppSettings settings,
        Action<string>? logInfo,
        Action<string>? logError,
        CancellationToken ct,
        Action<OutputResult>? onOutputFinished = null,
        Action<string>? onOutputStarting = null)
    {
        var result = new ImageConversionResult { SourcePath = pngPath };
        string stem = FileClassifier.SdrOutputStem(pngPath, settings.SdrSuffixEnabled);

        void RunAndTrack(string codec, string stage, string finalPath, Action<string> action)
        {
            onOutputStarting?.Invoke(Path.GetFileName(finalPath));
            var output = RunAtomicOutput(codec, stage, finalPath, action, logInfo, logError, ct);
            result.Outputs.Add(output);
            onOutputFinished?.Invoke(output);
        }

        if (settings.IsCodecEnabled("jpeg"))
        {
            var jpegEncoder = CodecCatalog.ParseJpegEncoder(settings.JpegEncoder);
            RunAndTrack(
                codec: "jpeg",
                stage: "sdr_jpeg",
                finalPath: stem + ".jpg",
                action: tmp => _engine.EncodeSdrJpeg(pngPath, tmp, settings.GetQuality("jpeg", 95), jpegEncoder));
        }

        if (settings.IsCodecEnabled("jpegxl"))
        {
            RunAndTrack(
                codec: "jpegxl",
                stage: "sdr_jxl",
                finalPath: stem + ".jxl",
                action: tmp => _engine.EncodeSdrJxl(pngPath, tmp, settings.GetQuality("jpegxl", 90)));
        }

        if (settings.IsCodecEnabled("heic"))
        {
            RunAndTrack(
                codec: "heic",
                stage: "sdr_heic",
                finalPath: stem + ".heic",
                action: tmp => _engine.EncodeSdrHeic(pngPath, tmp, settings.GetQuality("heic", 85)));
        }

        if (settings.IsCodecEnabled("avif"))
        {
            RunAndTrack(
                codec: "avif",
                stage: "sdr_avif",
                finalPath: stem + ".avif",
                action: tmp => _engine.EncodeSdrAvif(pngPath, tmp, settings.GetQuality("avif", 85)));
        }

        return result;
    }

    public ImageConversionResult ConvertHdr(
        string hdrPngPath,
        string? pairedSdrPngPath,
        AppSettings settings,
        Action<string>? logInfo,
        Action<string>? logError,
        CancellationToken ct,
        Action<OutputResult>? onOutputFinished = null,
        Action<string>? onOutputStarting = null)
    {
        var result = new ImageConversionResult { SourcePath = hdrPngPath };
        string pqStem = FileClassifier.HdrOutputStem(hdrPngPath, "HDR-PQ");
        string gmSfStem = FileClassifier.HdrOutputStem(hdrPngPath, "HDR-GM-SF");
        string gmHfStem = FileClassifier.HdrOutputStem(hdrPngPath, "HDR-GM-HF");
        string exrStem = FileClassifier.HdrOutputStem(hdrPngPath, "HDR");

        void RunAndTrack(string codec, string stage, string finalPath, Action<string> action)
        {
            onOutputStarting?.Invoke(Path.GetFileName(finalPath));
            var output = RunAtomicOutput(codec, stage, finalPath, action, logInfo, logError, ct);
            result.Outputs.Add(output);
            onOutputFinished?.Invoke(output);
        }

        // --- HDR / PQ outputs (Rec.2020 SMPTE ST 2084 PQ -> _HDR-PQ) ---
        if (settings.HdrPqEnabled)
        {
            if (settings.IsCodecEnabled("jpegxl"))
            {
                RunAndTrack(
                    codec: "jpegxl_pq",
                    stage: "hdr_pq_jxl",
                    finalPath: pqStem + ".jxl",
                    action: tmp => _engine.EncodeHdrPqJxl(hdrPngPath, tmp, settings.GetQuality("jpegxl", 90)));
            }

            if (settings.IsCodecEnabled("heic"))
            {
                RunAndTrack(
                    codec: "heic_pq",
                    stage: "hdr_pq_heic",
                    finalPath: pqStem + ".heic",
                    action: tmp => _engine.EncodeHdrPqHeic(hdrPngPath, tmp, settings.GetQuality("heic", 85)));
            }

            if (settings.IsCodecEnabled("avif"))
            {
                RunAndTrack(
                    codec: "avif_pq",
                    stage: "hdr_pq_avif",
                    finalPath: pqStem + ".avif",
                    action: tmp => _engine.EncodeHdrPqAvif(hdrPngPath, tmp, settings.GetQuality("avif", 85)));
            }
        }

        // --- HDR / GainMap SDR-first outputs (ISO 21496-1 -> _HDR-GM-SF: JPEG, JXL, HEIC, AVIF) ---
        if (settings.HdrGmEnabled)
        {
            if (settings.IsCodecEnabled("jpeg"))
            {
                var jpegEncoder = CodecCatalog.ParseJpegEncoder(settings.JpegEncoder);
                RunAndTrack(
                    codec: "jpeg_gm_sf",
                    stage: "hdr_gm_sf_jpeg",
                    finalPath: gmSfStem + ".jpg",
                    action: tmp => _engine.EncodeHdrGmJpeg(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("jpeg", 95), jpegEncoder));
            }

            if (settings.IsCodecEnabled("jpegxl"))
            {
                RunAndTrack(
                    codec: "jpegxl_gm_sf",
                    stage: "hdr_gm_sf_jxl",
                    finalPath: gmSfStem + ".jxl",
                    action: tmp => _engine.EncodeHdrGmJxl(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("jpegxl", 90), GainMapDirection.SdrFirst));
            }

            if (settings.IsCodecEnabled("heic"))
            {
                RunAndTrack(
                    codec: "heic_gm_sf",
                    stage: "hdr_gm_sf_heic",
                    finalPath: gmSfStem + ".heic",
                    action: tmp => _engine.EncodeHdrGmHeic(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("heic", 85), GainMapDirection.SdrFirst));
            }

            if (settings.IsCodecEnabled("avif"))
            {
                RunAndTrack(
                    codec: "avif_gm_sf",
                    stage: "hdr_gm_sf_avif",
                    finalPath: gmSfStem + ".avif",
                    action: tmp => _engine.EncodeHdrGmAvif(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("avif", 85), GainMapDirection.SdrFirst));
            }
        }

        // --- HDR / GainMap HDR-first outputs (Adobe PQ + GainMap -> _HDR-GM-HF: JXL, HEIC, AVIF) ---
        if (settings.HdrGmHfEnabled)
        {
            if (settings.IsCodecEnabled("jpegxl"))
            {
                RunAndTrack(
                    codec: "jpegxl_gm_hf",
                    stage: "hdr_gm_hf_jxl",
                    finalPath: gmHfStem + ".jxl",
                    action: tmp => _engine.EncodeHdrGmJxl(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("jpegxl", 90), GainMapDirection.HdrFirst));
            }

            if (settings.IsCodecEnabled("heic"))
            {
                RunAndTrack(
                    codec: "heic_gm_hf",
                    stage: "hdr_gm_hf_heic",
                    finalPath: gmHfStem + ".heic",
                    action: tmp => _engine.EncodeHdrGmHeic(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("heic", 85), GainMapDirection.HdrFirst));
            }

            if (settings.IsCodecEnabled("avif"))
            {
                RunAndTrack(
                    codec: "avif_gm_hf",
                    stage: "hdr_gm_hf_avif",
                    finalPath: gmHfStem + ".avif",
                    action: tmp => _engine.EncodeHdrGmAvif(
                        hdrPngPath, pairedSdrPngPath, tmp, settings.GetQuality("avif", 85), GainMapDirection.HdrFirst));
            }
        }

        // --- Linear HDR OpenEXR (HDR-only & independent of HDR/PQ and HDR/GM checkboxes!) ---
        if (settings.IsCodecEnabled("exr"))
        {
            var comp = CodecCatalog.ParseExrCompression(settings.ExrCompression);
            RunAndTrack(
                codec: "exr",
                stage: "hdr_exr",
                finalPath: exrStem + ".exr",
                action: tmp => _engine.EncodeHdrExr(hdrPngPath, tmp, comp, settings.ExrDwaLevel));
        }

        return result;
    }

    private static OutputResult RunAtomicOutput(
        string codec,
        string stage,
        string finalPath,
        Action<string> action,
        Action<string>? logInfo,
        Action<string>? logError,
        CancellationToken ct)
    {
        string dir = Path.GetDirectoryName(finalPath) ?? ".";
        string ext = Path.GetExtension(finalPath);
        string tempPath = Path.Combine(dir, $"Tempfile_{Guid.NewGuid():N}{ext}");
        string? lastError = null;

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            TryDelete(tempPath);

            try
            {
                action(tempPath);
                ct.ThrowIfCancellationRequested();

                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
                    throw new IOException($"Encoder produced empty or missing output: {tempPath}");

                File.Move(tempPath, finalPath, overwrite: true);
                if (attempt > 1)
                    logInfo?.Invoke($"Recovered {codec} ({Path.GetFileName(finalPath)}) on attempt {attempt}");
                else
                    logInfo?.Invoke($"Encoded {codec} -> {Path.GetFileName(finalPath)}");

                return new OutputResult(
                    Codec: codec,
                    Status: OutputStatus.Success,
                    OutputPath: finalPath,
                    Steps: [new StepResult(stage, StepStatus.Success, attempt)]);
            }
            catch (OperationCanceledException)
            {
                TryDelete(tempPath);
                throw;
            }
            catch (Exception ex) when (ct.IsCancellationRequested)
            {
                TryDelete(tempPath);
                throw new OperationCanceledException("Encoding cancelled.", ex, ct);
            }
            catch (Exception ex)
            {
                TryDelete(tempPath);
                lastError = ex.Message;
                logInfo?.Invoke($"Attempt {attempt}/{MaxAttempts} failed for {codec} ({Path.GetFileName(finalPath)}): {ex.Message}");
            }
        }

        logError?.Invoke($"FINAL FAILURE [{codec}] {Path.GetFileName(finalPath)}: {lastError}");
        return new OutputResult(
            Codec: codec,
            Status: OutputStatus.Failed,
            OutputPath: finalPath,
            Steps: [new StepResult(stage, StepStatus.Failed, MaxAttempts, lastError)],
            Reason: lastError);
    }

    internal static void TryDelete(string path)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                    return;
                File.Delete(path);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(35);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(35);
            }
            catch
            {
                return;
            }
        }
    }
}
