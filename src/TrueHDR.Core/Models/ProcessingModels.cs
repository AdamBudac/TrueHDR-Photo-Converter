namespace TrueHDR.Core.Models;

public enum StepStatus
{
    Success,
    Failed,
    SkippedDependency,
}

public enum OutputStatus
{
    Success,
    Failed,
    Unavailable,
}

public enum ProcessingOutcome
{
    Clean,
    Recovered,
    Partial,
    Fatal,
    Cancelled,
}

public sealed record ClassifiedFile(
    string FullPath,
    string NormalizedBase,
    bool IsHdr,
    bool IsBw,
    string Suffix,
    string Extension);

public sealed record RenamePlanEntry(
    ClassifiedFile Source,
    string TargetPath);

public sealed record StepResult(
    string Name,
    StepStatus Status,
    int Attempts,
    string? Reason = null);

public sealed record OutputResult(
    string Codec,
    OutputStatus Status,
    string? OutputPath,
    IReadOnlyList<StepResult> Steps,
    string? Reason = null)
{
    public bool Retried => Steps.Any(s => s.Attempts > 1);
    public bool Recovered => Status == OutputStatus.Success && Retried;
}

public sealed class ImageConversionResult
{
    public required string SourcePath { get; init; }
    public List<OutputResult> Outputs { get; } = [];
}

public sealed class ProcessingSummary
{
    public ProcessingOutcome Outcome { get; set; } = ProcessingOutcome.Clean;
    public int TotalImages { get; set; }
    public int ProcessedImages { get; set; }
    public int CleanOutputs { get; set; }
    public int RecoveredOutputs { get; set; }
    public int FailedOutputs { get; set; }
    public int UnavailableOutputs { get; set; }
    public string? OutputDirectory { get; set; }
    public string? MainLogPath { get; set; }
    public string? ErrorsLogPath { get; set; }
    public string? Message { get; set; }
    public List<string> FailureDetails { get; } = [];
    public TimeSpan Elapsed { get; set; }

    public int SucceededOutputs => CleanOutputs + RecoveredOutputs;

    public string Headline => Outcome switch
    {
        ProcessingOutcome.Clean => TotalImages == 0 ? "No images found" : "Processing completed",
        ProcessingOutcome.Recovered => "Processing completed after retries",
        ProcessingOutcome.Partial => "Processing completed with errors",
        ProcessingOutcome.Fatal => "Processing failed",
        ProcessingOutcome.Cancelled => "Processing cancelled",
        _ => "Processing completed",
    };
}

public enum ProgressStage
{
    Copying,
    ProcessingSdr,
    ProcessingHdr,
    Completed,
}

public sealed record ProgressUpdate(
    int Completed,
    int Total,
    string CurrentStage,
    string CurrentFile,
    int CompletedOutputs = 0,
    int TotalOutputs = 0,
    ProgressStage Stage = ProgressStage.ProcessingSdr,
    string CurrentOutputFile = "",
    int CurrentOutput = 0);
