using System.Diagnostics;
using InsomniaWatch.Services;
using InsomniaWatch.UI;

namespace InsomniaWatch;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool replaceExisting = args.Any(a => string.Equals(a, "--replace-instance", StringComparison.OrdinalIgnoreCase));
        bool startMinimized = args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

        using var singleInstance = new SingleInstanceGuard(replaceExisting);
        if (!singleInstance.IsPrimaryInstance)
        {
            return;
        }

        int showingUnhandledError = 0;
        MainForm? activeMainForm = null;
        bool appExiting = false;
        Application.ApplicationExit += (_, _) => appExiting = true;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            bool isShuttingDown = appExiting || (activeMainForm?.IsShuttingDown ?? false);
            if (isShuttingDown && e.Exception is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }

            Trace.TraceError("Unhandled UI thread exception: {0}", e.Exception);
            if (Interlocked.Exchange(ref showingUnhandledError, 1) == 0)
            {
                try
                {
                    MessageBox.Show(
                        e.Exception.Message,
                        "InsomniaWatch",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                finally
                {
                    Interlocked.Exchange(ref showingUnhandledError, 0);
                }
            }
        };

        ApplicationConfiguration.Initialize();

#pragma warning disable WFO5001
        Application.SetColorMode(SystemColorMode.System);
#pragma warning restore WFO5001

        using var mainForm = new MainForm(singleInstance, startMinimized);
        activeMainForm = mainForm;
        Application.Run(mainForm);
    }
}
