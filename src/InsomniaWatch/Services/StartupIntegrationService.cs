using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Startup;
using Microsoft.Win32;

namespace InsomniaWatch.Services;

/// <summary>
/// Zarządza autostartem w systemie Windows (Rejestr Run lub Harmonogram Zadań) oraz flagą zgodności <c>RUNASADMIN</c>.
/// </summary>
public sealed class StartupIntegrationService
{
    private const int ErrorCancelled = 1223;
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppCompatLayersRegistryPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    private const string AppEntryName = "InsomniaWatch";

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(8);
    private static readonly string SchTasksPath = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
    private static readonly Lazy<Encoding> CachedOemEncoding = new(ResolveOemEncoding);

    static StartupIntegrationService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public async Task<StartupConfigurationStatus> GetStatusAsync(
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var exePath = GetExecutablePath(language);
        if (AppCompatLayerHelper.IsDotNetHostExecutable(exePath))
        {
            return new StartupConfigurationStatus(false, false, false);
        }

        bool alwaysAdmin = ReadAlwaysRunAsAdmin(exePath);
        bool hasRunKey = ReadRegistryAutostartExists(exePath);
        var taskInfo = await CheckScheduledTaskInfoAsync(exePath, cancellationToken, language).ConfigureAwait(false);
        bool hasMatchingTask = taskInfo.State == ScheduledTaskQueryState.MatchesCurrentPath;

        return new StartupConfigurationStatus(
            IsAutostartEnabled: hasRunKey || hasMatchingTask,
            IsAutostartElevatedTask: hasMatchingTask,
            IsAlwaysRunAsAdminEnabled: alwaysAdmin);
    }

    public async Task<(CommandExecutionResult Result, StartupConfigurationStatus? UpdatedStatus)> SetAutostartWithStatusAsync(
        bool enabled,
        bool preferElevatedTask,
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var exePath = GetExecutablePath(language);
        if (AppCompatLayerHelper.IsDotNetHostExecutable(exePath))
        {
            return (
                new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: AppStrings.For(language).StartupDotNetHostNotSupported),
                null);
        }

        bool alwaysAdmin = ReadAlwaysRunAsAdmin(exePath);

        if (enabled)
        {
            if (preferElevatedTask)
            {
                var createResult = await CreateElevatedAutostartTaskAsync(exePath, cancellationToken, language).ConfigureAwait(false);
                if (!createResult.IsSuccess)
                {
                    return (createResult, null);
                }

                cancellationToken.ThrowIfCancellationRequested();
                DeleteRegistryAutostart();
                return (createResult, new StartupConfigurationStatus(true, true, alwaysAdmin));
            }

            var existingTask = await CheckScheduledTaskInfoAsync(exePath, cancellationToken, language).ConfigureAwait(false);
            if (existingTask.State == ScheduledTaskQueryState.QueryFailed)
            {
                return (existingTask.ErrorResult!, null);
            }

            if (existingTask.State == ScheduledTaskQueryState.MatchesCurrentPath)
            {
                var deleteResult = await DeleteElevatedAutostartTaskAsync(cancellationToken, language).ConfigureAwait(false);
                if (!deleteResult.IsSuccess)
                {
                    return (deleteResult, null);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            WriteRegistryAutostart(exePath, language);
            return (
                new CommandExecutionResult(0, string.Empty, string.Empty),
                new StartupConfigurationStatus(true, false, alwaysAdmin));
        }

        var disableTaskInfo = await CheckScheduledTaskInfoAsync(exePath, cancellationToken, language).ConfigureAwait(false);
        if (disableTaskInfo.State == ScheduledTaskQueryState.QueryFailed)
        {
            return (disableTaskInfo.ErrorResult!, null);
        }

        if (disableTaskInfo.State == ScheduledTaskQueryState.MatchesCurrentPath)
        {
            var deleteResult = await DeleteElevatedAutostartTaskAsync(cancellationToken, language).ConfigureAwait(false);
            if (!deleteResult.IsSuccess)
            {
                return (deleteResult, null);
            }
        }

        if (ReadRegistryAutostartExists(exePath))
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeleteRegistryAutostart();
        }

        return (
            new CommandExecutionResult(0, string.Empty, string.Empty),
            new StartupConfigurationStatus(false, false, alwaysAdmin));
    }

    public async Task<(CommandExecutionResult Result, StartupConfigurationStatus? UpdatedStatus)> SetAlwaysRunAsAdminWithStatusAsync(
        bool enabled,
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish,
        StartupConfigurationStatus? knownStatus = null)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var exePath = GetExecutablePath(language);
        if (AppCompatLayerHelper.IsDotNetHostExecutable(exePath))
        {
            return (
                new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: AppStrings.For(language).StartupDotNetHostNotSupported),
                null);
        }

        if (enabled)
        {
            // Program z flagą RUNASADMIN w kluczu Run jest pomijany przez Eksplorator Windows przy logowaniu,
            // więc aktywny autostart automatycznie przenosimy do Harmonogramu Zadań, o ile nie ma konfliktu z zadaniem innej ścieżki.
            bool hasAutostart;
            if (knownStatus is not null && !knownStatus.IsAutostartEnabled)
            {
                hasAutostart = false;
            }
            else
            {
                var taskInfo = await CheckScheduledTaskInfoAsync(exePath, cancellationToken, language).ConfigureAwait(false);
                if (taskInfo.State == ScheduledTaskQueryState.QueryFailed)
                {
                    return (taskInfo.ErrorResult!, null);
                }

                bool hasMatchingTask = taskInfo.State == ScheduledTaskQueryState.MatchesCurrentPath;
                bool hasMatchingRunKey = ReadRegistryAutostartExists(exePath);
                hasAutostart = hasMatchingRunKey || hasMatchingTask;

                if (hasAutostart)
                {
                    if (!hasMatchingTask)
                    {
                        if (taskInfo.State == ScheduledTaskQueryState.OtherPath)
                        {
                            return (
                                new CommandExecutionResult(
                                    -1,
                                    string.Empty,
                                    string.Empty,
                                    ErrorMessage: AppStrings.For(language).ScheduledTaskPathConflict(taskInfo.ConfiguredCommand ?? string.Empty)),
                                null);
                        }

                        if (taskInfo.State == ScheduledTaskQueryState.Missing)
                        {
                            var taskResult = await CreateElevatedAutostartTaskAsync(exePath, cancellationToken, language).ConfigureAwait(false);
                            if (!taskResult.IsSuccess)
                            {
                                return (taskResult, null);
                            }
                        }
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    if (hasMatchingRunKey)
                    {
                        DeleteRegistryAutostart();
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            WriteAlwaysRunAsAdmin(exePath, enabled: true);
            return (
                new CommandExecutionResult(0, string.Empty, string.Empty),
                new StartupConfigurationStatus(hasAutostart, hasAutostart, true));
        }

        bool autostartAfterDisable;
        if (knownStatus is not null && !knownStatus.IsAutostartElevatedTask)
        {
            autostartAfterDisable = knownStatus.IsAutostartEnabled;
        }
        else
        {
            var taskInfo = await CheckScheduledTaskInfoAsync(exePath, cancellationToken, language).ConfigureAwait(false);
            if (taskInfo.State == ScheduledTaskQueryState.QueryFailed)
            {
                return (taskInfo.ErrorResult!, null);
            }

            if (taskInfo.State == ScheduledTaskQueryState.MatchesCurrentPath)
            {
                var deleteResult = await DeleteElevatedAutostartTaskAsync(cancellationToken, language).ConfigureAwait(false);
                if (!deleteResult.IsSuccess)
                {
                    return (deleteResult, null);
                }

                cancellationToken.ThrowIfCancellationRequested();
                WriteRegistryAutostart(exePath, language);
                autostartAfterDisable = true;
            }
            else
            {
                autostartAfterDisable = ReadRegistryAutostartExists(exePath);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        WriteAlwaysRunAsAdmin(exePath, enabled: false);
        return (
            new CommandExecutionResult(0, string.Empty, string.Empty),
            new StartupConfigurationStatus(autostartAfterDisable, false, false));
    }

    private static string GetExecutablePath(AppLanguage language)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            throw new InvalidOperationException(AppStrings.For(language).PrivilegeExePathError);
        }

        return exePath;
    }

    private static string GetCurrentUserSid(AppLanguage language)
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User?.Value
            ?? throw new InvalidOperationException(AppStrings.For(language).CurrentUserSidError);
    }

    private static bool ReadRegistryAutostartExists(string currentExePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
        if (key?.GetValue(AppEntryName) is not string raw || string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var configuredExe = AppCompatLayerHelper.ExtractExecutablePathFromCommand(raw);
        return AppCompatLayerHelper.PathsMatch(configuredExe, currentExePath);
    }

    private static void WriteRegistryAutostart(string exePath, AppLanguage language)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunRegistryPath, writable: true);
        key.SetValue(
            AppEntryName,
            AppCompatLayerHelper.FormatRunRegistryCommand(exePath, language: language),
            RegistryValueKind.String);
    }

    private static void DeleteRegistryAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true);
        key?.DeleteValue(AppEntryName, throwOnMissingValue: false);
    }

    private static bool ReadAlwaysRunAsAdmin(string exePath)
    {
        if (AppCompatLayerHelper.IsDotNetHostExecutable(exePath))
        {
            return false;
        }

        using var key = Registry.CurrentUser.OpenSubKey(AppCompatLayersRegistryPath, writable: false);
        var value = key?.GetValue(exePath) as string;
        return AppCompatLayerHelper.HasRunAsAdmin(value);
    }

    private static void WriteAlwaysRunAsAdmin(string exePath, bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(AppCompatLayersRegistryPath, writable: true);
        var existing = key.GetValue(exePath) as string;

        if (enabled)
        {
            key.SetValue(exePath, AppCompatLayerHelper.EnableRunAsAdmin(existing), RegistryValueKind.String);
            return;
        }

        var updated = AppCompatLayerHelper.DisableRunAsAdmin(existing);
        if (updated is null)
        {
            key.DeleteValue(exePath, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(exePath, updated, RegistryValueKind.String);
        }
    }

    private static Task<ScheduledTaskQueryResult> CheckScheduledTaskInfoAsync(
        string currentExePath,
        CancellationToken cancellationToken,
        AppLanguage language) =>
        Task.Run(() => CheckScheduledTaskInfoCore(currentExePath, cancellationToken, language), cancellationToken);

    private static ScheduledTaskQueryResult CheckScheduledTaskInfoCore(
        string currentExePath,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var serviceType = Type.GetTypeFromProgID("Schedule.Service");
        if (serviceType is null)
        {
            return new ScheduledTaskQueryResult(
                ScheduledTaskQueryState.QueryFailed,
                ErrorResult: new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: AppStrings.For(language).SchTasksStartFailed));
        }

        object? service = null;
        object? rootFolder = null;
        object? task = null;

        try
        {
            service = Activator.CreateInstance(serviceType);
            if (service is null)
            {
                return new ScheduledTaskQueryResult(
                    ScheduledTaskQueryState.QueryFailed,
                    ErrorResult: new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: AppStrings.For(language).SchTasksStartFailed));
            }

            serviceType.InvokeMember("Connect", BindingFlags.InvokeMethod, null, service, null);
            rootFolder = service.GetType().InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, service, [@"\"]);
            if (rootFolder is null)
            {
                return new ScheduledTaskQueryResult(
                    ScheduledTaskQueryState.QueryFailed,
                    ErrorResult: new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: AppStrings.For(language).SchTasksStartFailed));
            }

            try
            {
                task = rootFolder.GetType().InvokeMember("GetTask", BindingFlags.InvokeMethod, null, rootFolder, [AppEntryName]);
            }
            catch (Exception ex)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var actual = ex is TargetInvocationException { InnerException: { } inner }
                    ? inner
                    : ex;

                if (actual is OperationCanceledException)
                {
                    throw actual;
                }

                if (actual is FileNotFoundException ||
                    actual is DirectoryNotFoundException ||
                    actual.HResult == unchecked((int)0x80070002) ||
                    actual.HResult == unchecked((int)0x80070003))
                {
                    return new ScheduledTaskQueryResult(ScheduledTaskQueryState.Missing);
                }

                return new ScheduledTaskQueryResult(
                    ScheduledTaskQueryState.QueryFailed,
                    ErrorResult: new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: actual.Message));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (task is null)
            {
                return new ScheduledTaskQueryResult(ScheduledTaskQueryState.Missing);
            }

            var xml = task.GetType().InvokeMember("Xml", BindingFlags.GetProperty, null, task, null) as string;
            cancellationToken.ThrowIfCancellationRequested();

            var taskCommand = ScheduledTaskXmlBuilder.ExtractCommandFromTaskXml(xml);
            bool matches = AppCompatLayerHelper.PathsMatch(taskCommand, currentExePath);
            return matches
                ? new ScheduledTaskQueryResult(ScheduledTaskQueryState.MatchesCurrentPath, ConfiguredCommand: taskCommand)
                : new ScheduledTaskQueryResult(ScheduledTaskQueryState.OtherPath, ConfiguredCommand: taskCommand);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var actual = ex is TargetInvocationException { InnerException: { } inner }
                ? inner
                : ex;

            if (actual is OperationCanceledException)
            {
                throw actual;
            }

            return new ScheduledTaskQueryResult(
                ScheduledTaskQueryState.QueryFailed,
                ErrorResult: new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: actual.Message));
        }
        finally
        {
            ReleaseComObject(task);
            ReleaseComObject(rootFolder);
            ReleaseComObject(service);
        }
    }

    private static void ReleaseComObject(object? obj)
    {
        if (obj is not null && Marshal.IsComObject(obj))
        {
            Marshal.FinalReleaseComObject(obj);
        }
    }

    private static async Task<CommandExecutionResult> CreateElevatedAutostartTaskAsync(
        string exePath,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        var xml = ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(exePath, GetCurrentUserSid(language), language: language);
        var tempPath = Path.Combine(Path.GetTempPath(), $"InsomniaWatch_Task_{Guid.NewGuid():N}.xml");

        try
        {
            await File.WriteAllTextAsync(
                tempPath,
                xml,
                new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
                cancellationToken).ConfigureAwait(false);

            string[] args = ["/Create", "/TN", AppEntryName, "/XML", tempPath, "/F"];
            return await RunSchTasksAdminRequiredAsync(args, cancellationToken, language).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
            }
        }
    }

    private static Task<CommandExecutionResult> DeleteElevatedAutostartTaskAsync(
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        return RunSchTasksAdminRequiredAsync(["/Delete", "/TN", AppEntryName, "/F"], cancellationToken, language);
    }

    private static Task<CommandExecutionResult> RunSchTasksAdminRequiredAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        return PrivilegeHelper.IsAdministrator()
            ? RunSchTasksDirectAsync(arguments, cancellationToken, language)
            : RunSchTasksElevatedAsync(arguments, cancellationToken, language);
    }

    private static Task<CommandExecutionResult> RunSchTasksDirectAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language) =>
        Task.Run(() => RunSchTasksDirectCoreAsync(arguments, cancellationToken, language), cancellationToken);

    private static async Task<CommandExecutionResult> RunSchTasksDirectCoreAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var strings = AppStrings.For(language);
        var encoding = CachedOemEncoding.Value;
        var psi = new ProcessStartInfo
        {
            FileName = SchTasksPath,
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
                return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.SchTasksStartFailed);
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
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.SchTasksTimeout);
        }
        catch (OperationCanceledException)
        {
            TryKillTree(process);
            throw;
        }
    }

    private static Task<CommandExecutionResult> RunSchTasksElevatedAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language) =>
        Task.Run(() => RunSchTasksElevatedCoreAsync(arguments, cancellationToken, language), cancellationToken);

    private static async Task<CommandExecutionResult> RunSchTasksElevatedCoreAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var strings = AppStrings.For(language);
        var psi = new ProcessStartInfo
        {
            FileName = SchTasksPath,
            Arguments = PowerCfgCommandBuilder.FormatArgumentsForShellExecute(arguments),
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
            return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.SchTasksAdminStartFailed);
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
                return new CommandExecutionResult(-1, string.Empty, string.Empty, ErrorMessage: strings.SchTasksTimeout);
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

    private enum ScheduledTaskQueryState
    {
        Missing,
        MatchesCurrentPath,
        OtherPath,
        QueryFailed
    }

    private sealed record ScheduledTaskQueryResult(
        ScheduledTaskQueryState State,
        string? ConfiguredCommand = null,
        CommandExecutionResult? ErrorResult = null);
}
