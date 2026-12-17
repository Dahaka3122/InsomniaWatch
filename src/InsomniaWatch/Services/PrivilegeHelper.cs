using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Startup;

namespace InsomniaWatch.Services;

/// <summary>
/// Narzędzia sprawdzania uprawnień administratora i ponownego uruchomienia z podniesionymi uprawnieniami (UAC).
/// </summary>
public static class PrivilegeHelper
{
    private const int ErrorCancelled = 1223;

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static bool TryRestartElevated(out string? errorMessage, AppLanguage language = AppLanguage.Polish)
    {
        errorMessage = null;
        var strings = AppStrings.For(language);
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            errorMessage = strings.PrivilegeExePathError;
            return false;
        }

        if (AppCompatLayerHelper.IsDotNetHostExecutable(exePath))
        {
            errorMessage = strings.StartupDotNetHostNotSupported;
            return false;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = "--replace-instance",
            UseShellExecute = true,
            Verb = "runas"
        };

        try
        {
            using var started = Process.Start(startInfo);
            return started is not null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            // Użytkownik anulował monit UAC.
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = strings.PrivilegeRestartError(ex.Message);
            return false;
        }
    }
}
