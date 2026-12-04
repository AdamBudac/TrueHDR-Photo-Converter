using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TrueHDR.Core.Cli;
using TrueHDR.Core.Services;

namespace TrueHDRPhotoConverter;

public static partial class Program
{
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int dwProcessId);

    private const int AttachParentProcess = -1;

    [STAThread]
    public static int Main(string[] args)
    {
        if (EncodeWorkerHost.IsWorkerInvocation(args))
            return EncodeWorkerHost.Run(args);

        if (CliRunner.IsCliInvocation(args))
        {
            AttachConsole(AttachParentProcess);
            return CliRunner.RunAsync(args).GetAwaiter().GetResult();
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
        return 0;
    }
}
