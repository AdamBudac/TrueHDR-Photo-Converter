using TrueHDR.Core.Cli;
using TrueHDR.Core.Models;
using TrueHDR.Core.Services;
using Xunit;

namespace TrueHDR.Core.Tests;

public class NativeInteropPipelineTests
{
    [Fact]
    public async Task BatchProcessor_EndToEnd_AllNativeCodecsSdrFirstAndHdrFirst()
    {
        var engine = new NativeCodecEngine();
        Assert.True(engine.IsAvailable(), "TrueHDRCore.dll must be available next to test runner");
        Assert.Equal(0x3FFu, engine.GetCapabilities());
        Assert.Contains("TrueHDRCore", engine.GetVersion());
        Assert.Contains("jpegli", engine.GetVersion());

        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_e2e_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            // Create synthetic paired 64x64 SDR + HDR PNGs with gradient detail via native libpng
            const uint W = 64, H = 64;
            byte[] sdr = new byte[W * H * 3];
            ushort[] hdr = new ushort[W * H * 3];
            for (uint y = 0; y < H; y++)
            {
                for (uint x = 0; x < W; x++)
                {
                    int i = (int)(y * W + x);
                    sdr[3 * i + 0] = (byte)((x * 4) & 0xFF);
                    sdr[3 * i + 1] = (byte)((y * 4) & 0xFF);
                    sdr[3 * i + 2] = (byte)(((x + y) * 2) & 0xFF);
                    hdr[3 * i + 0] = (ushort)(10000 + x * 600);
                    hdr[3 * i + 1] = (ushort)(8000 + y * 500);
                    hdr[3 * i + 2] = (ushort)(12000 + (x + y) * 250);
                }
            }
            NativeCodecEngine.WriteSyntheticPngRgb8(Path.Combine(tmp, "TestShot.png"), W, H, sdr);
            NativeCodecEngine.WriteSyntheticPngRgb16(Path.Combine(tmp, "TestShot_HDR.png"), W, H, hdr);

            // 1. Full pipeline with ALL modes enabled at once (SDR 4 + HDR-PQ 3 + HDR-GM-SF 4 + HDR-GM-HF 3 + HDR EXR 1 = 15 outputs!)
            var settings = new AppSettings
            {
                RenameEnabled = true,
                Prefix = "Auto",
                SpaceAfterPrefix = true,
                SdrEnabled = true,
                HdrPqEnabled = true,
                HdrGmEnabled = true,
                HdrGmHfEnabled = true,
                ExrCompression = "lj2k",
            };

            var progressEvents = new List<ProgressUpdate>();
            var syncProgress = new SyncProgress<ProgressUpdate>(progressEvents.Add);

            var processor = new BatchProcessor(engine);
            var summary = await processor.RunAsync(tmp, settings, overwriteOutput: true, progress: syncProgress);

            Assert.Equal(ProcessingOutcome.Clean, summary.Outcome);
            Assert.Equal(15, summary.CleanOutputs);
            Assert.Equal(0, summary.RecoveredOutputs);
            Assert.Equal(0, summary.FailedOutputs);

            // Verify 1-based current output index (1/15..15/15) for text + 0-based completed count for progress bar
            Assert.Contains(progressEvents, p => p.Stage == ProgressStage.Copying);
            Assert.Contains(progressEvents, p => p.Stage == ProgressStage.ProcessingSdr && p.Completed == 1 && p.Total == 2 && p.CurrentOutput == 1 && p.CompletedOutputs == 0 && p.TotalOutputs == 15 && p.CurrentFile == "Auto 1.png" && p.CurrentOutputFile == "Auto 1.jpg");
            Assert.Contains(progressEvents, p => p.Stage == ProgressStage.ProcessingSdr && p.Completed == 1 && p.Total == 2 && p.CurrentOutput == 3 && p.CompletedOutputs == 2 && p.TotalOutputs == 15 && p.CurrentFile == "Auto 1.png" && p.CurrentOutputFile == "Auto 1.heic");
            Assert.Contains(progressEvents, p => p.Stage == ProgressStage.ProcessingHdr && p.Completed == 2 && p.Total == 2 && p.CurrentOutput == 15 && p.CompletedOutputs == 15 && p.TotalOutputs == 15 && p.CurrentFile == "Auto 1_HDR.png" && p.CurrentOutputFile == "Auto 1_HDR.exr");
            Assert.Equal(ProgressStage.Completed, progressEvents[^1].Stage);
            Assert.Equal(15, progressEvents[^1].CompletedOutputs);
            Assert.Equal(15, progressEvents[^1].TotalOutputs);

            // Verify UTF-8 IPC encoding has zero BOM preamble bytes (prevents 0xEF JSON parse retry on 1st request)
            Assert.Empty(EncodeWorkerHost.Utf8NoBom.GetPreamble());

            string outDir = Path.Combine(tmp, "output");
            string[] expected =
            [
                "Auto 1.jpg", "Auto 1.jxl", "Auto 1.heic", "Auto 1.avif",
                "Auto 1_HDR-PQ.jxl", "Auto 1_HDR-PQ.heic", "Auto 1_HDR-PQ.avif",
                "Auto 1_HDR-GM-SF.jpg", "Auto 1_HDR-GM-SF.jxl", "Auto 1_HDR-GM-SF.heic", "Auto 1_HDR-GM-SF.avif",
                "Auto 1_HDR-GM-HF.jxl", "Auto 1_HDR-GM-HF.heic", "Auto 1_HDR-GM-HF.avif",
                "Auto 1_HDR.exr",
            ];
            foreach (string f in expected)
            {
                string full = Path.Combine(outDir, f);
                Assert.True(File.Exists(full), $"Missing expected output: {f}");
                Assert.True(new FileInfo(full).Length > 100, $"Output too small: {f}");
            }

            // 2. HDR-First ONLY mode (verifies BatchProcessor schedules HDR PNGs when only HdrGmHfEnabled is true)
            settings.SdrEnabled = false;
            settings.HdrPqEnabled = false;
            settings.HdrGmEnabled = false;
            settings.HdrGmHfEnabled = true;
            settings.CodecEnabled["exr"] = false;
            var summaryHfOnly = await processor.RunAsync(tmp, settings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summaryHfOnly.Outcome);
            Assert.Equal(3, summaryHfOnly.CleanOutputs);
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR-GM-HF.jxl")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR-GM-HF.heic")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR-GM-HF.avif")));

            // 3. EXR independence invariant: HDR/PQ=false & HDR/GM-SF=false & HDR/GM-HF=false still writes *_HDR.exr
            settings.HdrGmHfEnabled = false;
            settings.CodecEnabled["exr"] = true;
            var summaryExrOnly = await processor.RunAsync(tmp, settings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summaryExrOnly.Outcome);
            Assert.Equal(1, summaryExrOnly.CleanOutputs);
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR.exr")));

            // 4. Optional jpegli JPEG encoder end-to-end (both SDR JPEG and Ultra HDR JPEG)
            var jpegliSettings = new AppSettings
            {
                RenameEnabled = true,
                Prefix = "Auto",
                SpaceAfterPrefix = true,
                SdrEnabled = true,
                HdrPqEnabled = false,
                HdrGmEnabled = true,
                HdrGmHfEnabled = false,
                JpegEncoder = "jpegli",
                CodecEnabled = new Dictionary<string, bool>
                {
                    ["jpeg"] = true, ["jpegxl"] = false, ["heic"] = false, ["avif"] = false, ["exr"] = false,
                },
            };
            var summaryJpegli = await processor.RunAsync(tmp, jpegliSettings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summaryJpegli.Outcome);
            Assert.Equal(2, summaryJpegli.CleanOutputs);
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR-GM-SF.jpg")));

            // 5. Optional _SDR suffix end-to-end with native codecs (Color + B&W, Rename ON & OFF)
            NativeCodecEngine.WriteSyntheticPngRgb8(Path.Combine(tmp, "TestShot_BW.png"), W, H, sdr);
            NativeCodecEngine.WriteSyntheticPngRgb16(Path.Combine(tmp, "TestShot_BW_HDR.png"), W, H, hdr);

            var sdrSuffixSettings = new AppSettings
            {
                RenameEnabled = true,
                Prefix = "Auto",
                SpaceAfterPrefix = true,
                SdrEnabled = true,
                SdrSuffixEnabled = true,
                HdrPqEnabled = false,
                HdrGmEnabled = true,
                HdrGmHfEnabled = false,
                CodecEnabled = new Dictionary<string, bool>
                {
                    ["jpeg"] = true, ["jpegxl"] = false, ["heic"] = false, ["avif"] = true, ["exr"] = false,
                },
            };
            var summarySdrSuffix = await processor.RunAsync(tmp, sdrSuffixSettings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summarySdrSuffix.Outcome);
            Assert.Equal(8, summarySdrSuffix.CleanOutputs); // 2 SDR PNGs x 2 codecs + 2 HDR PNGs x 2 GM-SF codecs
            foreach (string f in new[]
            {
                "Auto 1_SDR.png", "Auto 1_SDR.jpg", "Auto 1_SDR.avif",
                "Auto 1_BW_SDR.png", "Auto 1_BW_SDR.jpg", "Auto 1_BW_SDR.avif",
                "Auto 1_HDR.png", "Auto 1_HDR-GM-SF.jpg", "Auto 1_HDR-GM-SF.avif",
                "Auto 1_BW_HDR.png", "Auto 1_BW_HDR-GM-SF.jpg", "Auto 1_BW_HDR-GM-SF.avif",
            })
            {
                Assert.True(File.Exists(Path.Combine(outDir, f)), $"Missing expected _SDR-mode output: {f}");
            }
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public async Task BatchProcessor_And_Cli_SdrSuffixEnabled_PreservesCompanionPairingAndLogsColorSpace()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_sdrsuffix_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            // Minimal valid PNGs (no native DLL needed): Display P3 SDR, B&W SDR, Rec.2020 HLG HDR, B&W HDR
            WriteMinimalPng(Path.Combine(tmp, "Shot.png"), [("cICP", [12, 13, 0, 1])]);
            WriteMinimalPng(Path.Combine(tmp, "Shot_BW.png"), [("sRGB", [0])]);
            WriteMinimalPng(Path.Combine(tmp, "Shot_HDR.png"), [("cICP", [9, 18, 0, 1])]);
            WriteMinimalPng(Path.Combine(tmp, "Shot_BW_HDR.png"), [("cICP", [9, 16, 0, 1])]);

            var fake = new RecordingCodecEngine();
            var processor = new BatchProcessor(fake);
            var settings = new AppSettings
            {
                RenameEnabled = true,
                Prefix = "Auto",
                SpaceAfterPrefix = true,
                SdrEnabled = true,
                SdrSuffixEnabled = true,
                HdrPqEnabled = false,
                HdrGmEnabled = true,
                HdrGmHfEnabled = false,
                CodecEnabled = new Dictionary<string, bool>
                {
                    ["jpeg"] = true, ["jpegxl"] = false, ["heic"] = false, ["avif"] = false, ["exr"] = false,
                },
            };

            var summary = await processor.RunAsync(tmp, settings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summary.Outcome);

            string outDir = Path.Combine(tmp, "output");
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_SDR.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_SDR.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_BW_SDR.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_BW_SDR.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_HDR-GM-SF.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_BW_HDR-GM-SF.jpg")));

            // Verify Gain Map companion pairing matched the _SDR and _BW_SDR copied PNGs!
            Assert.Contains(fake.GmPairs, p =>
                Path.GetFileName(p.HdrPng) == "Auto 1_HDR.png" &&
                Path.GetFileName(p.SdrPng) == "Auto 1_SDR.png");
            Assert.Contains(fake.GmPairs, p =>
                Path.GetFileName(p.HdrPng) == "Auto 1_BW_HDR.png" &&
                Path.GetFileName(p.SdrPng) == "Auto 1_BW_SDR.png");

            // Verify non-canonical PNG color spaces (Display P3 SDR & HLG HDR) were logged
            string logText = File.ReadAllText(summary.MainLogPath!);
            Assert.Contains("Display P3 SDR -> normalized to sRGB", logText);
            Assert.Contains("HLG (Rec.2020) -> normalized to Rec.2020 PQ", logText);

            // RenameEnabled=false + SdrSuffixEnabled=true (and idempotency on existing _SDR filename)
            WriteMinimalPng(Path.Combine(tmp, "Already_SDR.png"), [("sRGB", [0])]);
            settings.RenameEnabled = false;
            var summaryNoRename = await processor.RunAsync(tmp, settings, overwriteOutput: true);
            Assert.Equal(ProcessingOutcome.Clean, summaryNoRename.Outcome);
            Assert.True(File.Exists(Path.Combine(outDir, "Shot.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Shot_SDR.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Shot_BW.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Shot_BW_SDR.jpg")));
            Assert.True(File.Exists(Path.Combine(outDir, "Already_SDR.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Already_SDR.jpg")));
            Assert.False(File.Exists(Path.Combine(outDir, "Already_SDR_SDR.jpg")));

            // CLI --sdr-suffix and --no-sdr-suffix override settings_data.cfg cleanly
            string cfgPath = Path.Combine(tmp, "cli_test.cfg");
            settings.RenameEnabled = true;
            settings.SdrSuffixEnabled = false;
            SettingsStore.Save(settings, cfgPath);

            int rcOn = await CliRunner.RunAsync(["--cli", "--input", tmp, "--settings", cfgPath, "--overwrite", "--sdr-suffix"], fake);
            Assert.Equal(0, rcOn);
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1_SDR.jpg")));

            settings.SdrSuffixEnabled = true;
            SettingsStore.Save(settings, cfgPath);
            int rcOff = await CliRunner.RunAsync(["--cli", "--input", tmp, "--settings", cfgPath, "--overwrite", "--no-sdr-suffix"], fake);
            Assert.Equal(0, rcOff);
            Assert.True(File.Exists(Path.Combine(outDir, "Auto 1.jpg")));
            Assert.False(File.Exists(Path.Combine(outDir, "Auto 1_SDR.jpg")));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    private static void WriteMinimalPng(string path, (string Type, byte[] Data)[] extraChunks)
    {
        using var fs = File.Create(path);
        fs.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(fs, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);
        foreach (var (type, data) in extraChunks)
            WriteChunk(fs, type, data);
        WriteChunk(fs, "IDAT", [0x78, 0x9C, 0x63, 0x00, 0x00, 0x00, 0x02, 0x00, 0x01]);
        WriteChunk(fs, "IEND", []);
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(lenBuf, (uint)data.Length);
        s.Write(lenBuf);
        s.Write(System.Text.Encoding.ASCII.GetBytes(type));
        s.Write(data);
        s.Write([0, 0, 0, 0]);
    }

    private sealed class RecordingCodecEngine : ICodecEngine
    {
        public List<(string HdrPng, string? SdrPng, string OutPath)> GmPairs { get; } = [];
        public string GetVersion() => "RecordingFake";
        public uint GetCapabilities() => 0x3FF;
        public bool IsAvailable() => true;

        private static void Touch(string outPath) => File.WriteAllBytes(outPath, new byte[128]);
        public void EncodeSdrJpeg(string inputPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) => Touch(outputJpg);
        public void EncodeSdrAvif(string inputPng, string outputAvif, int quality) => Touch(outputAvif);
        public void EncodeSdrJxl(string inputPng, string outputJxl, int quality) => Touch(outputJxl);
        public void EncodeSdrHeic(string inputPng, string outputHeic, int quality) => Touch(outputHeic);
        public void EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality) => Touch(outputAvif);
        public void EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality) => Touch(outputHeic);
        public void EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality) => Touch(outputJxl);
        public void EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo)
        {
            GmPairs.Add((inputHdrPng, inputSdrPng, outputJpg));
            Touch(outputJpg);
        }
        public void EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, GainMapDirection direction)
        {
            GmPairs.Add((inputHdrPng, inputSdrPng, outputAvif));
            Touch(outputAvif);
        }
        public void EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, GainMapDirection direction)
        {
            GmPairs.Add((inputHdrPng, inputSdrPng, outputHeic));
            Touch(outputHeic);
        }
        public void EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, GainMapDirection direction)
        {
            GmPairs.Add((inputHdrPng, inputSdrPng, outputJxl));
            Touch(outputJxl);
        }
        public void EncodeHdrExr(string inputHdrPng, string outputExr, ExrCompression compression, float dwaLevel) => Touch(outputExr);
    }

    [Fact]
    public async Task BatchProcessor_Cancel_AbortsImmediatelyAndDeletesPartialTempFiles()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"truehdr_cancel_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            byte[] sdr = new byte[16 * 16 * 3];
            NativeCodecEngine.WriteSyntheticPngRgb8(Path.Combine(tmp, "Shot.png"), 16, 16, sdr);

            using var started = new ManualResetEventSlim(false);
            using var abortSignal = new ManualResetEventSlim(false);
            var fakeEngine = new BlockingAbortableEngine(started, abortSignal);
            var settings = new AppSettings
            {
                SdrEnabled = true,
                HdrPqEnabled = false,
                HdrGmEnabled = false,
                HdrGmHfEnabled = false,
                CodecEnabled = new Dictionary<string, bool>
                {
                    ["jpeg"] = false, ["jpegxl"] = false, ["heic"] = true, ["avif"] = false, ["exr"] = false,
                },
            };

            using var cts = new CancellationTokenSource();
            var processor = new BatchProcessor(fakeEngine);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Task<ProcessingSummary> runTask = processor.RunAsync(tmp, settings, overwriteOutput: true, ct: cts.Token);

            Assert.True(started.Wait(TimeSpan.FromSeconds(5)), "Encoder should have started");
            sw.Restart();
            cts.Cancel();

            var summary = await runTask;
            sw.Stop();

            Assert.Equal(ProcessingOutcome.Cancelled, summary.Outcome);
            Assert.True(sw.ElapsedMilliseconds < 1500, $"Expected instant cancel, took {sw.ElapsedMilliseconds} ms");

            string outDir = Path.Combine(tmp, "output");
            Assert.Empty(Directory.GetFiles(outDir, "Tempfile_*"));
            Assert.Empty(Directory.GetFiles(outDir, "*.heic"));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class BlockingAbortableEngine(ManualResetEventSlim started, ManualResetEventSlim abortSignal)
        : ICodecEngine, IAbortableCodecEngine
    {
        public string GetVersion() => "FakeAbortable";
        public uint GetCapabilities() => 0x3FF;
        public bool IsAvailable() => true;
        public void AbortCurrentWork() => abortSignal.Set();

        public void EncodeSdrHeic(string inputPng, string outputHeic, int quality)
        {
            // Simulate partially written temp output while a slow native codec runs
            File.WriteAllBytes(outputHeic, [1, 2, 3, 4]);
            started.Set();
            if (abortSignal.Wait(TimeSpan.FromSeconds(30)))
                throw new OperationCanceledException("Aborted immediately.");
        }

        public void EncodeSdrJpeg(string inputPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) { }
        public void EncodeSdrAvif(string inputPng, string outputAvif, int quality) { }
        public void EncodeSdrJxl(string inputPng, string outputJxl, int quality) { }
        public void EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality) { }
        public void EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality) { }
        public void EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality) { }
        public void EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) { }
        public void EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, GainMapDirection direction) { }
        public void EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, GainMapDirection direction) { }
        public void EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, GainMapDirection direction) { }
        public void EncodeHdrExr(string inputHdrPng, string outputExr, ExrCompression compression, float dwaLevel) { }
    }
}
