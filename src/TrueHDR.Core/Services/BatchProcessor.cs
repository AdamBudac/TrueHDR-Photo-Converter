using System.Diagnostics;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

public sealed class BatchProcessor
{
    private readonly ICodecEngine _engine;

    public BatchProcessor(ICodecEngine engine)
    {
        _engine = engine;
    }

    public Task<ProcessingSummary> RunAsync(
        string inputDir,
        AppSettings settings,
        bool overwriteOutput,
        IProgress<ProgressUpdate>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() => RunSync(inputDir, settings.Clone(), overwriteOutput, progress, ct));
    }

    private ProcessingSummary RunSync(
        string inputDir,
        AppSettings settings,
        bool overwriteOutput,
        IProgress<ProgressUpdate>? progress,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var summary = new ProcessingSummary();

        string logsDir = SettingsStore.ResolveLogsDir();
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string mainLogPath = Path.Combine(logsDir, $"run_{stamp}.log");
        string errorsLogPath = Path.Combine(logsDir, $"run_{stamp}_errors.log");
        summary.MainLogPath = mainLogPath;
        summary.ErrorsLogPath = errorsLogPath;

        using var mainWriter = new StreamWriter(mainLogPath, append: false);
        using var errWriter = new StreamWriter(errorsLogPath, append: false);
        void LogInfo(string msg) => mainWriter.WriteLine($"{DateTime.Now:HH:mm:ss} [INFO] {msg}");
        void LogErr(string msg)
        {
            string line = $"{DateTime.Now:HH:mm:ss} [ERROR] {msg}";
            mainWriter.WriteLine(line);
            errWriter.WriteLine(line);
        }

        string? outputDir = null;
        using CancellationTokenRegistration cancelReg = _engine is IAbortableCodecEngine abortable
            ? ct.Register(abortable.AbortCurrentWork)
            : default;

        try
        {
            if (string.IsNullOrWhiteSpace(inputDir) || !Directory.Exists(inputDir))
                throw new DirectoryNotFoundException($"Input directory not found: {inputDir}");

            outputDir = Path.Combine(inputDir, "output");
            summary.OutputDirectory = outputDir;

            if (Directory.Exists(outputDir))
            {
                if (!overwriteOutput)
                    throw new IOException($"Output directory already exists: {outputDir}");
                Directory.Delete(outputDir, recursive: true);
            }
            Directory.CreateDirectory(outputDir);

            LogInfo($"Engine: {_engine.GetVersion()}");
            LogInfo($"Input : {inputDir}");
            LogInfo($"Output: {outputDir}");

            var classified = FileClassifier.DiscoverAndClassify(inputDir);
            if (classified.Count == 0)
            {
                summary.Outcome = ProcessingOutcome.Clean;
                summary.Message = "No PNG files were found in the input folder.";
                summary.Elapsed = sw.Elapsed;
                return summary;
            }

            // Copy & rename non-destructively into output/
            progress?.Report(new ProgressUpdate(0, classified.Count, "Copying source files", "", 0, 0, ProgressStage.Copying));
            var plan = FileRenamer.BuildRenamePlan(classified, outputDir, settings);
            FileRenamer.ExecuteCopyPlan(plan, overwrite: true, ct);
            LogInfo($"Copied {plan.Count} source PNG file(s) into output/");

            var copiedPngs = plan
                .Select(p => p.TargetPath)
                .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var classifiedCopied = copiedPngs.Select(FileClassifier.Classify).ToList();
            foreach (var item in classifiedCopied)
            {
                var colorInfo = PngMetadataInspector.InspectColorInfo(item.FullPath);
                string? notice = colorInfo.GetNormalizationNotice(item.IsHdr);
                if (!string.IsNullOrEmpty(notice))
                    LogInfo($"Color space [{Path.GetFileName(item.FullPath)}]: {notice}");
            }

            var sdrPngs = classifiedCopied.Where(c => !c.IsHdr).Select(c => c.FullPath).ToList();
            var hdrPngs = classifiedCopied.Where(c => c.IsHdr).Select(c => c.FullPath).ToList();

            var workItems = new List<(string Kind, string Path, string? PairedSdr)>();
            if (settings.SdrEnabled)
            {
                foreach (string p in sdrPngs)
                    workItems.Add(("SDR", p, null));
            }
            if (settings.HdrPqEnabled || settings.HdrGmEnabled || settings.HdrGmHfEnabled || settings.IsCodecEnabled("exr"))
            {
                foreach (string p in hdrPngs)
                {
                    string? pair = FileClassifier.FindPairedSdrPng(p, sdrPngs);
                    workItems.Add(("HDR", p, pair));
                }
            }

            summary.TotalImages = workItems.Count;
            int totalOutputs = workItems.Sum(w => ConversionPipeline.CountExpectedOutputs(w.Kind, settings));
            int completedOutputs = 0;
            var pipeline = new ConversionPipeline(_engine);

            for (int i = 0; i < workItems.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var (kind, path, pair) = workItems[i];
                string fileName = Path.GetFileName(path);
                int currentInput = i + 1;
                ProgressStage stage = kind == "HDR" ? ProgressStage.ProcessingHdr : ProgressStage.ProcessingSdr;
                string stageLabel = $"Processing {kind}";
                string currentOutputFile = "";
                int currentOutputNumber = completedOutputs;

                if (ConversionPipeline.CountExpectedOutputs(kind, settings) == 0)
                {
                    progress?.Report(new ProgressUpdate(
                        currentInput,
                        workItems.Count,
                        stageLabel,
                        fileName,
                        completedOutputs,
                        totalOutputs,
                        stage,
                        currentOutputFile,
                        currentOutputNumber));
                }

                void OnOutputStarting(string outputFileName)
                {
                    currentOutputFile = outputFileName;
                    currentOutputNumber = Math.Min(totalOutputs, completedOutputs + 1);
                    progress?.Report(new ProgressUpdate(
                        currentInput,
                        workItems.Count,
                        stageLabel,
                        fileName,
                        completedOutputs,
                        totalOutputs,
                        stage,
                        currentOutputFile,
                        currentOutputNumber));
                }

                void OnOutputFinished(OutputResult _)
                {
                    completedOutputs++;
                    progress?.Report(new ProgressUpdate(
                        currentInput,
                        workItems.Count,
                        stageLabel,
                        fileName,
                        completedOutputs,
                        totalOutputs,
                        stage,
                        currentOutputFile,
                        currentOutputNumber));
                }

                ImageConversionResult imgRes = kind switch
                {
                    "SDR" => pipeline.ConvertSdr(path, settings, LogInfo, LogErr, ct, OnOutputFinished, OnOutputStarting),
                    "HDR" => pipeline.ConvertHdr(path, pair, settings, LogInfo, LogErr, ct, OnOutputFinished, OnOutputStarting),
                    _ => new ImageConversionResult { SourcePath = path },
                };

                summary.ProcessedImages++;
                foreach (var o in imgRes.Outputs)
                {
                    switch (o.Status)
                    {
                        case OutputStatus.Success when o.Recovered:
                            summary.RecoveredOutputs++;
                            break;
                        case OutputStatus.Success:
                            summary.CleanOutputs++;
                            break;
                        case OutputStatus.Failed:
                            summary.FailedOutputs++;
                            summary.FailureDetails.Add($"{fileName} [{o.Codec}]: {o.Reason}");
                            break;
                        case OutputStatus.Unavailable:
                            summary.UnavailableOutputs++;
                            break;
                    }
                }
            }

            progress?.Report(new ProgressUpdate(
                workItems.Count,
                workItems.Count,
                "Completed",
                "",
                completedOutputs,
                totalOutputs,
                ProgressStage.Completed));

            if (summary.FailedOutputs > 0 && summary.SucceededOutputs == 0)
                summary.Outcome = ProcessingOutcome.Fatal;
            else if (summary.FailedOutputs > 0 || summary.UnavailableOutputs > 0)
                summary.Outcome = ProcessingOutcome.Partial;
            else if (summary.RecoveredOutputs > 0)
                summary.Outcome = ProcessingOutcome.Recovered;
            else
                summary.Outcome = ProcessingOutcome.Clean;
        }
        catch (OperationCanceledException)
        {
            CleanupTempFiles(outputDir);
            LogInfo("Processing cancelled immediately by user; unfinished temporary files removed.");
            summary.Outcome = ProcessingOutcome.Cancelled;
            summary.Message = "";
        }
        catch (Exception ex)
        {
            CleanupTempFiles(outputDir);
            LogErr($"FATAL: {ex}");
            summary.Outcome = ProcessingOutcome.Fatal;
            summary.Message = ex.Message;
            summary.FailureDetails.Add(ex.Message);
        }
        finally
        {
            sw.Stop();
            summary.Elapsed = sw.Elapsed;
            LogInfo($"Finished with outcome={summary.Outcome} in {summary.Elapsed.TotalSeconds:F2}s " +
                    $"(clean={summary.CleanOutputs}, recovered={summary.RecoveredOutputs}, failed={summary.FailedOutputs})");
        }

        return summary;
    }

    private static void CleanupTempFiles(string? outputDir)
    {
        if (string.IsNullOrEmpty(outputDir) || !Directory.Exists(outputDir))
            return;

        try
        {
            foreach (string tmp in Directory.EnumerateFiles(outputDir, "Tempfile_*", SearchOption.TopDirectoryOnly))
                ConversionPipeline.TryDelete(tmp);
        }
        catch
        {
            // Ignore cleanup errors on shutdown
        }
    }
}
