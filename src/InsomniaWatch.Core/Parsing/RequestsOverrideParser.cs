using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Parsing;

/// <summary>
/// Parser wyjścia polecenia <c>powercfg /requestsoverride</c>.
/// </summary>
public static class RequestsOverrideParser
{
    public static PowerOverridesSnapshot Parse(
        string output,
        int exitCode,
        DateTimeOffset? capturedAt = null,
        AppLanguage language = AppLanguage.Polish)
    {
        var timestamp = capturedAt ?? DateTimeOffset.UtcNow;
        var raw = output ?? string.Empty;

        if (exitCode != 0)
        {
            var error = string.IsNullOrWhiteSpace(raw)
                ? AppStrings.For(language).PowerCfgExitCodeError("/requestsoverride", exitCode)
                : raw.Trim();
            return new PowerOverridesSnapshot(timestamp, error, Array.Empty<PowerOverrideEntry>(), raw);
        }

        var entries = new List<PowerOverrideEntry>();
        PowerCallerType? currentSection = null;

        var lines = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            if (TryParseSectionHeader(trimmed, out var sectionType))
            {
                currentSection = sectionType;
                continue;
            }

            if (currentSection is null)
            {
                continue;
            }

            if (TryParseOverrideLine(trimmed, out var name, out var flags))
            {
                entries.Add(new PowerOverrideEntry(currentSection.Value, name, flags));
            }
        }

        return new PowerOverridesSnapshot(timestamp, ErrorMessage: null, entries, raw);
    }

    private static bool TryParseSectionHeader(string trimmed, out PowerCallerType callerType)
    {
        callerType = PowerCallerType.Unknown;
        if (!trimmed.StartsWith('[') || !trimmed.EndsWith(']'))
        {
            return false;
        }

        var tag = trimmed[1..^1].Trim().ToUpperInvariant();
        switch (tag)
        {
            case "SERVICE":
            case "USŁUGA":
            case "USLUGA":
                callerType = PowerCallerType.Service;
                return true;
            case "PROCESS":
            case "PROCES":
                callerType = PowerCallerType.Process;
                return true;
            case "DRIVER":
            case "STEROWNIK":
                callerType = PowerCallerType.Driver;
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseOverrideLine(string trimmed, out string name, out OverrideRequestFlags flags)
    {
        name = string.Empty;
        flags = OverrideRequestFlags.None;

        var remaining = trimmed.AsSpan().TrimEnd();

        // Flagi znajdują się zawsze na końcu wiersza jako wielkie słowa kluczowe; zostawiamy co najmniej jeden niepusty token nazwy.
        while (!remaining.IsEmpty)
        {
            int lastSpace = remaining.LastIndexOfAny(' ', '\t');
            if (lastSpace < 0)
            {
                break;
            }

            var prefix = remaining[..lastSpace].TrimEnd();
            if (prefix.IsEmpty)
            {
                break;
            }

            ReadOnlySpan<char> lastToken = remaining[(lastSpace + 1)..];
            var parsedFlag = ParseFlagToken(lastToken);
            if (parsedFlag == OverrideRequestFlags.None || flags.HasFlag(parsedFlag))
            {
                break;
            }

            flags |= parsedFlag;
            remaining = prefix;
        }

        if (flags == OverrideRequestFlags.None || remaining.IsEmpty)
        {
            return false;
        }

        name = remaining.Trim().ToString();
        return !string.IsNullOrEmpty(name);
    }

    private static OverrideRequestFlags ParseFlagToken(ReadOnlySpan<char> token)
    {
        if (token.Equals("DISPLAY", StringComparison.Ordinal))
        {
            return OverrideRequestFlags.Display;
        }

        if (token.Equals("SYSTEM", StringComparison.Ordinal))
        {
            return OverrideRequestFlags.System;
        }

        if (token.Equals("AWAYMODE", StringComparison.Ordinal))
        {
            return OverrideRequestFlags.AwayMode;
        }

        return OverrideRequestFlags.None;
    }
}
