using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TrueHDR.Core.Models;

namespace TrueHDR.Core.Services;

/// <summary>
/// Optional interface for codec engines that support immediate OS-level abort of an in-flight native encode.
/// </summary>
public interface IAbortableCodecEngine
{
    void AbortCurrentWork();
}

internal sealed class WorkerRequest
{
    [JsonPropertyName("op")] public string Op { get; set; } = "";
    [JsonPropertyName("in")] public string InputPath { get; set; } = "";
    [JsonPropertyName("sdr")] public string? SdrPath { get; set; }
    [JsonPropertyName("out")] public string OutputPath { get; set; } = "";
    [JsonPropertyName("q")] public int Quality { get; set; }
    [JsonPropertyName("dir")] public int Direction { get; set; }
    [JsonPropertyName("jenc")] public int JpegEncoder { get; set; }
    [JsonPropertyName("comp")] public int Compression { get; set; }
    [JsonPropertyName("dwa")] public float DwaLevel { get; set; }
}

internal sealed class WorkerResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("err")] public string? Error { get; set; }
}

[JsonSerializable(typeof(WorkerRequest))]
[JsonSerializable(typeof(WorkerResponse))]
internal sealed partial class WorkerJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Hidden child worker host invoked via <c>TrueHDRPhotoConverter.exe --worker-loop --parent-pid &lt;pid&gt;</c>.
/// Runs <see cref="NativeCodecEngine"/> calls in an isolated process so clicking Stop kills native
/// x265/libaom/libjxl/OpenEXR calls instantaneously without risking GUI heap corruption.
/// </summary>
public static class EncodeWorkerHost
{
    public const string WorkerArg = "--worker-loop";
    public static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static bool IsWorkerInvocation(string[] args) =>
        args.Length > 0 && string.Equals(args[0], WorkerArg, StringComparison.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        Console.InputEncoding = Utf8NoBom;
        Console.OutputEncoding = Utf8NoBom;

        // Guarantee zero orphaned worker processes even if the parent GUI is terminated unexpectedly
        for (int i = 1; i + 1 < args.Length; i++)
        {
            if (string.Equals(args[i], "--parent-pid", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[i + 1], out int parentPid))
            {
                StartParentWatchdog(parentPid);
                break;
            }
        }

        var engine = new NativeCodecEngine();
        string? line;
        while ((line = Console.In.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            WorkerResponse resp;
            try
            {
                string cleanLine = line.TrimStart('\uFEFF');
                var req = JsonSerializer.Deserialize(cleanLine, WorkerJsonContext.Default.WorkerRequest)
                    ?? throw new InvalidDataException("Empty worker request.");

                if (string.Equals(req.Op, "quit", StringComparison.OrdinalIgnoreCase))
                    return 0;

                Dispatch(engine, req);
                resp = new WorkerResponse { Ok = true };
            }
            catch (Exception ex)
            {
                resp = new WorkerResponse { Ok = false, Error = ex.Message };
            }

            Console.Out.WriteLine(JsonSerializer.Serialize(resp, WorkerJsonContext.Default.WorkerResponse));
            Console.Out.Flush();
        }

        return 0;
    }

    private static void Dispatch(NativeCodecEngine engine, WorkerRequest req)
    {
        switch (req.Op)
        {
            case "sdr_jpeg":
                engine.EncodeSdrJpeg(req.InputPath, req.OutputPath, req.Quality, (JpegEncoder)req.JpegEncoder);
                break;
            case "sdr_avif":
                engine.EncodeSdrAvif(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "sdr_heic":
                engine.EncodeSdrHeic(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "sdr_jxl":
                engine.EncodeSdrJxl(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "hdr_pq_avif":
                engine.EncodeHdrPqAvif(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "hdr_pq_heic":
                engine.EncodeHdrPqHeic(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "hdr_pq_jxl":
                engine.EncodeHdrPqJxl(req.InputPath, req.OutputPath, req.Quality);
                break;
            case "hdr_gm_jpeg":
                engine.EncodeHdrGmJpeg(req.InputPath, req.SdrPath, req.OutputPath, req.Quality, (JpegEncoder)req.JpegEncoder);
                break;
            case "hdr_gm_avif":
                engine.EncodeHdrGmAvif(req.InputPath, req.SdrPath, req.OutputPath, req.Quality, (GainMapDirection)req.Direction);
                break;
            case "hdr_gm_heic":
                engine.EncodeHdrGmHeic(req.InputPath, req.SdrPath, req.OutputPath, req.Quality, (GainMapDirection)req.Direction);
                break;
            case "hdr_gm_jxl":
                engine.EncodeHdrGmJxl(req.InputPath, req.SdrPath, req.OutputPath, req.Quality, (GainMapDirection)req.Direction);
                break;
            case "hdr_exr":
                engine.EncodeHdrExr(req.InputPath, req.OutputPath, (ExrCompression)req.Compression, req.DwaLevel);
                break;
            default:
                throw new NotSupportedException($"Unknown worker op: {req.Op}");
        }
    }

    private static void StartParentWatchdog(int parentPid)
    {
        var thread = new Thread(() =>
        {
            try
            {
                using var parent = Process.GetProcessById(parentPid);
                parent.WaitForExit();
            }
            catch
            {
                // Parent already exited
            }
            Environment.Exit(0);
        })
        {
            IsBackground = true,
            Name = "ParentWatchdog",
        };
        thread.Start();
    }
}

/// <summary>
/// Runs native encoding inside a persistent hidden child worker process (<c>--worker-loop</c>).
/// Calling <see cref="AbortCurrentWork"/> terminates the worker process tree immediately (&lt;50 ms),
/// unblocking the pipeline so unfinished temporary files are deleted right away.
/// </summary>
public sealed class OutOfProcessCodecEngine : ICodecEngine, IAbortableCodecEngine, IDisposable
{
    private readonly NativeCodecEngine _metaEngine = new();
    private readonly string _workerExePath;
    private readonly object _sync = new();
    private Process? _process;
    private volatile bool _aborted;
    private bool _disposed;

    public OutOfProcessCodecEngine(string? workerExePath = null)
    {
        _workerExePath = workerExePath
            ?? Environment.ProcessPath
            ?? throw new InvalidOperationException("Cannot determine worker executable path.");
    }

    public string GetVersion() => _metaEngine.GetVersion();
    public uint GetCapabilities() => _metaEngine.GetCapabilities();
    public bool IsAvailable() => _metaEngine.IsAvailable();

    public void AbortCurrentWork()
    {
        _aborted = true;
        Process? proc;
        lock (_sync)
        {
            proc = _process;
            _process = null;
        }
        KillProcessQuietly(proc);
    }

    private Process EnsureWorkerStarted()
    {
        lock (_sync)
        {
            if (_aborted)
                throw new OperationCanceledException("Encoding cancelled.");

            if (_process is not null && !_process.HasExited)
                return _process;

            var psi = new ProcessStartInfo
            {
                FileName = _workerExePath,
                Arguments = $"{EncodeWorkerHost.WorkerArg} --parent-pid {Environment.ProcessId}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = EncodeWorkerHost.Utf8NoBom,
                StandardOutputEncoding = EncodeWorkerHost.Utf8NoBom,
                StandardErrorEncoding = EncodeWorkerHost.Utf8NoBom,
            };

            _process = Process.Start(psi)
                ?? throw new InvalidOperationException($"Failed to launch encoder worker: {_workerExePath}");
            return _process;
        }
    }

    private void Send(WorkerRequest req)
    {
        if (_aborted)
            throw new OperationCanceledException("Encoding cancelled.");

        Process proc = EnsureWorkerStarted();
        try
        {
            string payload = JsonSerializer.Serialize(req, WorkerJsonContext.Default.WorkerRequest);
            proc.StandardInput.WriteLine(payload);
            proc.StandardInput.Flush();

            string? reply = proc.StandardOutput.ReadLine();
            if (_aborted)
                throw new OperationCanceledException("Encoding cancelled.");

            if (reply is null)
            {
                string stderr = "";
                try { stderr = proc.StandardError.ReadToEnd().Trim(); } catch { }
                throw new IOException(string.IsNullOrEmpty(stderr)
                    ? "Encoder worker terminated unexpectedly."
                    : $"Encoder worker terminated unexpectedly: {stderr}");
            }

            var resp = JsonSerializer.Deserialize(reply.TrimStart('\uFEFF'), WorkerJsonContext.Default.WorkerResponse)
                ?? throw new InvalidDataException("Invalid response from encoder worker.");

            if (!resp.Ok)
                throw new InvalidOperationException(resp.Error ?? "Native encoding failed.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch when (_aborted)
        {
            // Pipe broken because AbortCurrentWork() killed the worker process — translate to clean cancellation
            throw new OperationCanceledException("Encoding cancelled.");
        }
    }

    public void EncodeSdrJpeg(string inputPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) =>
        Send(new WorkerRequest { Op = "sdr_jpeg", InputPath = inputPng, OutputPath = outputJpg, Quality = quality, JpegEncoder = (int)encoder });

    public void EncodeSdrAvif(string inputPng, string outputAvif, int quality) =>
        Send(new WorkerRequest { Op = "sdr_avif", InputPath = inputPng, OutputPath = outputAvif, Quality = quality });

    public void EncodeSdrHeic(string inputPng, string outputHeic, int quality) =>
        Send(new WorkerRequest { Op = "sdr_heic", InputPath = inputPng, OutputPath = outputHeic, Quality = quality });

    public void EncodeSdrJxl(string inputPng, string outputJxl, int quality) =>
        Send(new WorkerRequest { Op = "sdr_jxl", InputPath = inputPng, OutputPath = outputJxl, Quality = quality });

    public void EncodeHdrPqAvif(string inputHdrPng, string outputAvif, int quality) =>
        Send(new WorkerRequest { Op = "hdr_pq_avif", InputPath = inputHdrPng, OutputPath = outputAvif, Quality = quality });

    public void EncodeHdrPqHeic(string inputHdrPng, string outputHeic, int quality) =>
        Send(new WorkerRequest { Op = "hdr_pq_heic", InputPath = inputHdrPng, OutputPath = outputHeic, Quality = quality });

    public void EncodeHdrPqJxl(string inputHdrPng, string outputJxl, int quality) =>
        Send(new WorkerRequest { Op = "hdr_pq_jxl", InputPath = inputHdrPng, OutputPath = outputJxl, Quality = quality });

    public void EncodeHdrGmJpeg(string inputHdrPng, string? inputSdrPng, string outputJpg, int quality, JpegEncoder encoder = JpegEncoder.LibjpegTurbo) =>
        Send(new WorkerRequest { Op = "hdr_gm_jpeg", InputPath = inputHdrPng, SdrPath = inputSdrPng, OutputPath = outputJpg, Quality = quality, JpegEncoder = (int)encoder });

    public void EncodeHdrGmAvif(string inputHdrPng, string? inputSdrPng, string outputAvif, int quality, GainMapDirection direction) =>
        Send(new WorkerRequest { Op = "hdr_gm_avif", InputPath = inputHdrPng, SdrPath = inputSdrPng, OutputPath = outputAvif, Quality = quality, Direction = (int)direction });

    public void EncodeHdrGmHeic(string inputHdrPng, string? inputSdrPng, string outputHeic, int quality, GainMapDirection direction) =>
        Send(new WorkerRequest { Op = "hdr_gm_heic", InputPath = inputHdrPng, SdrPath = inputSdrPng, OutputPath = outputHeic, Quality = quality, Direction = (int)direction });

    public void EncodeHdrGmJxl(string inputHdrPng, string? inputSdrPng, string outputJxl, int quality, GainMapDirection direction) =>
        Send(new WorkerRequest { Op = "hdr_gm_jxl", InputPath = inputHdrPng, SdrPath = inputSdrPng, OutputPath = outputJxl, Quality = quality, Direction = (int)direction });

    public void EncodeHdrExr(string inputHdrPng, string outputExr, ExrCompression compression, float dwaLevel) =>
        Send(new WorkerRequest { Op = "hdr_exr", InputPath = inputHdrPng, OutputPath = outputExr, Compression = (int)compression, DwaLevel = dwaLevel });

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Process? proc;
        lock (_sync)
        {
            proc = _process;
            _process = null;
        }
        if (proc is null) return;

        try
        {
            if (!proc.HasExited)
            {
                try
                {
                    proc.StandardInput.WriteLine("""{"op":"quit"}""");
                    proc.StandardInput.Flush();
                    proc.WaitForExit(500);
                }
                catch { }
            }
        }
        finally
        {
            KillProcessQuietly(proc);
        }
    }

    private static void KillProcessQuietly(Process? proc)
    {
        if (proc is null) return;
        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(1500);
            }
        }
        catch
        {
            // Process already terminated
        }
        finally
        {
            try { proc.Dispose(); } catch { }
        }
    }
}
