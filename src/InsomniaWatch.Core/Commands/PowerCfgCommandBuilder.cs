using System.Text;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Commands;

/// <summary>
/// Powód odrzucenia danych wejściowych dla polecenia <c>powercfg /requestsoverride</c>.
/// </summary>
public enum OverrideValidationError
{
    None,
    InvalidCallerType,
    EmptyName,
    NameTooLong,
    InvalidCharacters,
    MissingFlags
}

/// <summary>
/// Walidowany generator argumentów polecenia <c>powercfg /requestsoverride</c>.
/// </summary>
public static class PowerCfgCommandBuilder
{
    public const int MaxTargetNameLength = 260;

    public static bool TryBuildSetOverrideArguments(
        PowerCallerType callerType,
        string? name,
        OverrideRequestFlags flags,
        out IReadOnlyList<string> arguments,
        out OverrideValidationError error)
    {
        arguments = Array.Empty<string>();

        if (!TryMapCallerType(callerType, out var typeToken))
        {
            error = OverrideValidationError.InvalidCallerType;
            return false;
        }

        if (!TryValidateAndNormalizeName(name, out var cleanName, out error))
        {
            return false;
        }

        if (flags == OverrideRequestFlags.None)
        {
            error = OverrideValidationError.MissingFlags;
            return false;
        }

        var args = new List<string>(6)
        {
            "/requestsoverride",
            typeToken,
            cleanName
        };

        if (flags.HasFlag(OverrideRequestFlags.Display))
        {
            args.Add("DISPLAY");
        }

        if (flags.HasFlag(OverrideRequestFlags.System))
        {
            args.Add("SYSTEM");
        }

        if (flags.HasFlag(OverrideRequestFlags.AwayMode))
        {
            args.Add("AWAYMODE");
        }

        arguments = args;
        error = OverrideValidationError.None;
        return true;
    }

    public static IReadOnlyList<string> BuildSetOverrideArguments(
        PowerCallerType callerType,
        string name,
        OverrideRequestFlags flags,
        AppLanguage language = AppLanguage.Polish)
    {
        if (TryBuildSetOverrideArguments(callerType, name, flags, out var args, out var error))
        {
            return args;
        }

        var paramName = error switch
        {
            OverrideValidationError.InvalidCallerType => nameof(callerType),
            OverrideValidationError.MissingFlags => nameof(flags),
            _ => nameof(name)
        };
        throw new ArgumentException(AppStrings.For(language).ValidationErrorMessage(error), paramName);
    }

    public static IReadOnlyList<string> BuildRemoveOverrideArguments(
        PowerCallerType callerType,
        string name,
        AppLanguage language = AppLanguage.Polish)
    {
        var typeToken = ValidateCallerType(callerType, language);
        var cleanName = ValidateAndNormalizeName(name, language);

        return
        [
            "/requestsoverride",
            typeToken,
            cleanName
        ];
    }

    public static string FormatCommandForDisplay(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return "powercfg " + FormatArgumentsForShellExecute(args);
    }

    public static string FormatArgumentsForShellExecute(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var formatted = new List<string>(args.Count);
        foreach (var arg in args)
        {
            formatted.Add(QuoteArgumentForCommandLine(arg));
        }

        return string.Join(' ', formatted);
    }

    private static string QuoteArgumentForCommandLine(string arg)
    {
        if (arg.Length == 0)
        {
            return "\"\"";
        }

        if (arg.IndexOfAny([' ', '\t', '"']) < 0)
        {
            return arg;
        }

        var sb = new StringBuilder(arg.Length + 4);
        sb.Append('"');

        int backslashCount = 0;
        foreach (var ch in arg)
        {
            if (ch == '\\')
            {
                backslashCount++;
                continue;
            }

            if (ch == '"')
            {
                sb.Append('\\', backslashCount * 2 + 1);
                sb.Append('"');
                backslashCount = 0;
                continue;
            }

            if (backslashCount > 0)
            {
                sb.Append('\\', backslashCount);
                backslashCount = 0;
            }

            sb.Append(ch);
        }

        if (backslashCount > 0)
        {
            sb.Append('\\', backslashCount * 2);
        }

        sb.Append('"');
        return sb.ToString();
    }

    public static string ValidateCallerType(PowerCallerType callerType, AppLanguage language = AppLanguage.Polish)
    {
        if (TryMapCallerType(callerType, out var token))
        {
            return token;
        }

        throw new ArgumentException(AppStrings.For(language).ValidationErrorMessage(OverrideValidationError.InvalidCallerType), nameof(callerType));
    }

    public static string ValidateAndNormalizeName(string? name, AppLanguage language = AppLanguage.Polish)
    {
        if (TryValidateAndNormalizeName(name, out var normalized, out var error))
        {
            return normalized;
        }

        throw new ArgumentException(AppStrings.For(language).ValidationErrorMessage(error), nameof(name));
    }

    private static bool TryMapCallerType(PowerCallerType callerType, out string token)
    {
        switch (callerType)
        {
            case PowerCallerType.Process:
                token = "PROCESS";
                return true;
            case PowerCallerType.Service:
                token = "SERVICE";
                return true;
            case PowerCallerType.Driver:
                token = "DRIVER";
                return true;
            default:
                token = string.Empty;
                return false;
        }
    }

    private static bool TryValidateAndNormalizeName(
        string? name,
        out string normalized,
        out OverrideValidationError error)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(name))
        {
            error = OverrideValidationError.EmptyName;
            return false;
        }

        var trimmed = name.Trim();
        if (trimmed.Length > MaxTargetNameLength)
        {
            error = OverrideValidationError.NameTooLong;
            return false;
        }

        foreach (var ch in trimmed)
        {
            if (ch == '"' || char.IsControl(ch))
            {
                error = OverrideValidationError.InvalidCharacters;
                return false;
            }
        }

        normalized = trimmed;
        error = OverrideValidationError.None;
        return true;
    }
}
