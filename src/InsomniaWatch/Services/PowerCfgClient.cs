using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Services;

/// <summary>
/// Klient wywołujący systemowe narzędzie <c>powercfg.exe</c> bezpośrednio bez pośrednictwa powłoki.
/// </summary>
public sealed class PowerCfgClient
{
    private const int ErrorCancelled = 1223;
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(6);
    private static readonly string PowerCfgPath = Path.Combine(Environment.SystemDirectory, "powercfg.exe");
    private static readonly Lazy<Encoding> CachedOemEncoding = new(ResolveOemEncoding);

    static PowerCfgClient()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public async Task<PowerRequestsSnapshot> GetRequestsAsync(
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        var result = await RunPowerCfgAsync(["/requests"], cancellationToken, language).ConfigureAwait(false);
        var combined = MergeOutput(result.StandardOutput, result.StandardError);
        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            return new PowerRequestsSnapshot(
                DateTimeOffset.Now,
                RequiresElevation: false,
                ErrorMessage: result.ErrorMessage,
                Entries: Array.Empty<PowerRequestEntry>(),
                RawOutput: combined);
        }

        return PowerRequestsParser.Parse(combined, result.ExitCode, DateTimeOffset.Now, language);
    }

    public async Task<LastWakeSnapshot> GetLastWakeAsync(
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        var result = await RunPowerCfgAsync(["/lastwake"], cancellationToken, language).ConfigureAwait(false);
        var combined = MergeOutput(result.StandardOutput, result.StandardError);
        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            return new LastWakeSnapshot(
                DateTimeOffset.Now,
                WakeHistoryCount: 0,
                WakeSourceCount: 0,
                Sources: Array.Empty<WakeSourceInfo>(),
                RawOutput: combined,
                ErrorMessage: result.ErrorMessage);
        }

        return LastWakeParser.Parse(combined, result.ExitCode, DateTimeOffset.Now, language);
    }

    public async Task<PowerOverridesSnapshot> GetOverridesAsync(
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        var result = await RunPowerCfgAsync(["/requestsoverride"], cancellationToken, language).ConfigureAwait(false);
        var combined = MergeOutput(result.StandardOutput, result.StandardError);
        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            return new PowerOverridesSnapshot(
                DateTimeOffset.Now,
                ErrorMessage: result.ErrorMessage,
                Entries: Array.Empty<PowerOverrideEntry>(),
                RawOutput: combined);
        }

        return RequestsOverrideParser.Parse(combined, result.ExitCode, DateTimeOffset.Now, language);
    }

    public async Task<CommandExecutionResult> ApplyOverrideAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        cancellationToken.ThrowIfCancellationRequested();

        if (PrivilegeHelper.IsAdministrator())
        {
            return await RunPowerCfgAsync(arguments, cancellationToken, language).ConfigureAwait(false);
        }

        return await RunElevatedPowerCfgAsync(arguments, cancellationToken, language).ConfigureAwait(false);
    }

    private static Task<CommandExecutionResult> RunPowerCfgAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language) =>
        Task.Run(() => RunPowerCfgCoreAsync(arguments, cancellationToken, language), cancellationToken);

    private static async Task<CommandExecutionResult> RunPowerCfgCoreAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var strings = AppStrings.For(language);
        var encoding = CachedOemEncoding.Value;
        var psi = new ProcessStartInfo
        {
            FileName = PowerCfgPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = encoding,
            StandardErrorEncoding = encoding
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
            {
                return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.PowerCfgStartFailed);
            }
        }
        catch (Exception ex)
        {
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: ex.Message);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(CommandTimeout);

        try
        {
            var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            return new CommandExecutionResult(process.ExitCode, stdoutTask.Result, stderrTask.Result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKillTree(process);
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.PowerCfgTimeout);
        }
        catch (OperationCanceledException)
        {
            TryKillTree(process);
            throw;
        }
    }

    private static Task<CommandExecutionResult> RunElevatedPowerCfgAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language) =>
        Task.Run(() => RunElevatedPowerCfgCoreAsync(arguments, cancellationToken, language), cancellationToken);

    private static async Task<CommandExecutionResult> RunElevatedPowerCfgCoreAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var strings = AppStrings.For(language);
        var formattedArgs = PowerCfgCommandBuilder.FormatArgumentsForShellExecute(arguments);
        var psi = new ProcessStartInfo
        {
            FileName = PowerCfgPath,
            Arguments = formattedArgs,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process? process;
        try
        {
            process = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return new CommandExecutionResult(-1, string.Empty, string.Empty, CancelledByUser: true);
        }
        catch (Exception ex)
        {
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: ex.Message);
        }

        if (process is null)
        {
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.PowerCfgAdminStartFailed);
        }

        using (process)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                return new CommandExecutionResult(process.ExitCode, string.Empty, string.Empty);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.PowerCfgTimeout);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
        }
    }

    private static Encoding ResolveOemEncoding()
    {
        try
        {
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        }
        catch
        {
            return Encoding.UTF8;
        }
    }

    private static string MergeOutput(string stdout, string stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return stdout;
        }

        if (string.IsNullOrWhiteSpace(stdout))
        {
            return stderr;
        }

        return stdout.TrimEnd() + Environment.NewLine + stderr.TrimStart();
    }

    private static void TryKillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
        }
    }
}
