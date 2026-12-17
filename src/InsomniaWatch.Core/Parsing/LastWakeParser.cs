using System.Globalization;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Parsing;

/// <summary>
/// Parser wyjścia polecenia <c>powercfg /lastwake</c>.
/// </summary>
public static class LastWakeParser
{
    public static LastWakeSnapshot Parse(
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
                ? AppStrings.For(language).PowerCfgExitCodeError("/lastwake", exitCode)
                : raw.Trim();
            return new LastWakeSnapshot(timestamp, 0, 0, Array.Empty<WakeSourceInfo>(), raw, error);
        }

        int wakeHistoryCount = 0;
        int wakeSourceCount = 0;
        var sources = new List<WakeSourceInfo>();

        bool inSourceBlock = false;
        string currentType = string.Empty;
        string? friendlyName = null;
        string? description = null;
        string? manufacturer = null;
        string? instancePath = null;
        var extraLines = new List<string>();

        void FlushSource()
        {
            if (!inSourceBlock)
            {
                return;
            }

            sources.Add(new WakeSourceInfo(
                currentType,
                friendlyName,
                description,
                manufacturer,
                instancePath,
                extraLines.ToArray()));

            inSourceBlock = false;
            currentType = string.Empty;
            friendlyName = null;
            description = null;
            manufacturer = null;
            instancePath = null;
            extraLines.Clear();
        }

        var lines = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            if (TryParseDashCount(trimmed, out var countLabel, out var countValue))
            {
                if (IsHistoryCountLabel(countLabel))
                {
                    wakeHistoryCount = countValue;
                    continue;
                }

                if (IsSourceCountLabel(countLabel))
                {
                    wakeSourceCount = countValue;
                    continue;
                }
            }

            if (IsWakeHistoryHeader(trimmed))
            {
                FlushSource();
                continue;
            }

            if (IsWakeSourceHeader(trimmed))
            {
                FlushSource();
                inSourceBlock = true;
                continue;
            }

            if (!inSourceBlock)
            {
                continue;
            }

            var colonIdx = trimmed.IndexOf(':');
            if (colonIdx > 0)
            {
                var key = trimmed[..colonIdx].Trim();
                var value = trimmed[(colonIdx + 1)..].Trim();

                if (MatchesKey(key, "Type", "Typ"))
                {
                    currentType = value;
                }
                else if (MatchesKey(key, "Friendly Name", "Przyjazna nazwa"))
                {
                    friendlyName = value;
                }
                else if (MatchesKey(key, "Description", "Opis"))
                {
                    description = value;
                }
                else if (MatchesKey(key, "Manufacturer", "Producent"))
                {
                    manufacturer = value;
                }
                else if (MatchesKey(key, "Instance Path", "Ścieżka wystąpienia", "Sciezka wystapienia"))
                {
                    instancePath = value;
                }
                else
                {
                    extraLines.Add(trimmed);
                }
            }
            else
            {
                extraLines.Add(trimmed);
            }
        }

        FlushSource();

        return new LastWakeSnapshot(
            timestamp,
            wakeHistoryCount,
            wakeSourceCount,
            sources,
            raw,
            ErrorMessage: null);
    }

    private static bool TryParseDashCount(string line, out string label, out int count)
    {
        label = string.Empty;
        count = 0;

        var dashIndex = line.LastIndexOf(" - ", StringComparison.Ordinal);
        if (dashIndex <= 0)
        {
            return false;
        }

        var countSpan = line.AsSpan(dashIndex + 3).Trim();
        if (!int.TryParse(countSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
        {
            return false;
        }

        label = line[..dashIndex].Trim();
        return true;
    }

    private static bool IsHistoryCountLabel(string label) =>
        label.Contains("Wake History Count", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("Liczba historii", StringComparison.OrdinalIgnoreCase);

    private static bool IsSourceCountLabel(string label) =>
        label.Contains("Wake Source Count", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("Liczba źródeł", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("Liczba zrodel", StringComparison.OrdinalIgnoreCase);

    private static bool IsWakeHistoryHeader(string trimmed) =>
        (trimmed.StartsWith("Wake History [", StringComparison.OrdinalIgnoreCase) ||
         trimmed.StartsWith("Historia wznawiania [", StringComparison.OrdinalIgnoreCase)) &&
        trimmed.EndsWith(']');

    private static bool IsWakeSourceHeader(string trimmed) =>
        (trimmed.StartsWith("Wake Source [", StringComparison.OrdinalIgnoreCase) ||
         trimmed.StartsWith("Źródło wznawiania [", StringComparison.OrdinalIgnoreCase) ||
         trimmed.StartsWith("Zrodlo wznawiania [", StringComparison.OrdinalIgnoreCase)) &&
        trimmed.EndsWith(']');

    private static bool MatchesKey(string key, params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.Equals(key, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
