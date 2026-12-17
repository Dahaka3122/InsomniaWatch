using System.Globalization;
using InsomniaWatch.Core.Localization;
using Microsoft.Win32;

namespace InsomniaWatch.Services;

/// <summary>
/// Zapisuje i odczytuje wybrany język interfejsu z rejestru bieżącego użytkownika.
/// </summary>
public sealed class LanguagePreferenceService
{
    private const string RegistryPath = @"Software\InsomniaWatch";
    private const string LanguageValueName = "Language";

    public AppLanguage LoadLanguage()
    {
        var systemFallback = AppLanguageHelper.DetectSystemDefault(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: false);
            var stored = key?.GetValue(LanguageValueName) as string;
            return AppLanguageHelper.ParseCode(stored, systemFallback);
        }
        catch
        {
            return systemFallback;
        }
    }

    public void SaveLanguage(AppLanguage language)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath, writable: true);
            key.SetValue(LanguageValueName, AppLanguageHelper.ToCode(language), RegistryValueKind.String);
        }
        catch
        {
        }
    }
}
