namespace InsomniaWatch.Core.Localization;

/// <summary>
/// Obsługiwane języki interfejsu użytkownika aplikacji InsomniaWatch.
/// </summary>
public enum AppLanguage
{
    Polish,
    English
}

/// <summary>
/// Narzędzia konwersji kodów języka oraz wykrywania domyślnego języka systemu.
/// </summary>
public static class AppLanguageHelper
{
    public static string ToCode(AppLanguage language) => language switch
    {
        AppLanguage.English => "en",
        _ => "pl"
    };

    public static AppLanguage ParseCode(string? code, AppLanguage fallback)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return fallback;
        }

        var trimmed = code.Trim();
        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("en-", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.English;
        }

        if (trimmed.Equals("pl", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("pl-", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.Polish;
        }

        return fallback;
    }

    public static AppLanguage DetectSystemDefault(string? twoLetterIsoLanguageName)
    {
        return string.Equals(twoLetterIsoLanguageName?.Trim(), "pl", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.Polish
            : AppLanguage.English;
    }
}
