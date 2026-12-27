using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Parsing;

/// <summary>
/// Parser wyjścia polecenia <c>powercfg /requests</c> dla angielskiej i polskiej wersji systemu Windows.
/// </summary>
public static class PowerRequestsParser
{
    private static readonly PowerRequestCategory[] OrdinalCategories =
    [
        PowerRequestCategory.Display,
        PowerRequestCategory.System,
        PowerRequestCategory.AwayMode,
        PowerRequestCategory.Execution,
        PowerRequestCategory.PerfBoost,
        PowerRequestCategory.ActiveLockScreen
    ];

    private static readonly string[] ElevationMarkers =
    [
        "administrator",
        "elevated",
        "uprawnień administratora",
        "podwyższonym",
        "access is denied",
        "odmowa dostępu"
    ];

    private static readonly string[] EmptySectionMarkers =
    [
        "none.",
        "none",
        "brak.",
        "brak",
        "keine.",
        "aucun."
    ];

    public static PowerRequestsSnapshot Parse(
        string output,
        int exitCode,
        DateTimeOffset? capturedAt = null,
        AppLanguage language = AppLanguage.Polish)
    {
        var timestamp = capturedAt ?? DateTimeOffset.UtcNow;
        var raw = output ?? string.Empty;

        if (exitCode != 0 && ContainsElevationHint(raw))
        {
            return new PowerRequestsSnapshot(
                timestamp,
                RequiresElevation: true,
                ErrorMessage: null,
                Entries: Array.Empty<PowerRequestEntry>(),
                RawOutput: raw);
        }

        if (exitCode != 0 && string.IsNullOrWhiteSpace(raw))
        {
            return new PowerRequestsSnapshot(
                timestamp,
                RequiresElevation: false,
                ErrorMessage: AppStrings.For(language).PowerCfgExitCodeError("/requests", exitCode),
                Entries: Array.Empty<PowerRequestEntry>(),
                RawOutput: raw);
        }

        var entries = new List<PowerRequestEntry>();
        PowerRequestCategory? currentCategory = null;
        int sectionOrdinal = 0;
        int emptySectionMarkerCount = 0;
        bool hasUnrecognizedContent = false;

        PowerCallerType pendingCallerType = PowerCallerType.Unknown;
        string? pendingRawCaller = null;
        var pendingReasonLines = new List<string>();

        void FlushPending()
        {
            if (currentCategory is null || pendingRawCaller is null)
            {
                return;
            }

            var (overrideName, secondaryId) = ExtractCallerTarget(pendingCallerType, pendingRawCaller);
            var reason = pendingReasonLines.Count > 0 ? string.Join(" | ", pendingReasonLines) : null;

            entries.Add(new PowerRequestEntry(
                currentCategory.Value,
                pendingCallerType,
                pendingRawCaller,
                overrideName,
                secondaryId,
                reason));

            pendingCallerType = PowerCallerType.Unknown;
            pendingRawCaller = null;
            pendingReasonLines.Clear();
        }

        var lines = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        bool previousLineWasBlank = true;
        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                previousLineWasBlank = true;
                continue;
            }

            bool allowOrdinalFallback = pendingRawCaller is null || previousLineWasBlank;
            if (TryParseSectionHeader(rawLine, trimmed, sectionOrdinal, allowOrdinalFallback, out var nextCategory))
            {
                FlushPending();
                currentCategory = nextCategory;
                sectionOrdinal++;
                previousLineWasBlank = false;
                continue;
            }

            previousLineWasBlank = false;

            if (currentCategory is null)
            {
                hasUnrecognizedContent = true;
                continue;
            }

            if (IsEmptySectionMarker(trimmed))
            {
                FlushPending();
                emptySectionMarkerCount++;
                continue;
            }

            if (TryParseCallerLine(trimmed, out var callerType, out var rawCaller))
            {
                FlushPending();
                pendingCallerType = callerType;
                pendingRawCaller = rawCaller;
                continue;
            }

            if (pendingRawCaller is not null)
            {
                pendingReasonLines.Add(trimmed);
            }
            else
            {
                hasUnrecognizedContent = true;
            }
        }

        FlushPending();

        if (exitCode != 0 && entries.Count == 0)
        {
            return new PowerRequestsSnapshot(
                timestamp,
                RequiresElevation: false,
                ErrorMessage: raw.Trim(),
                Entries: entries,
                RawOutput: raw);
        }

        bool unrecognizedOutput =
            sectionOrdinal == 0 ||
            hasUnrecognizedContent ||
            (entries.Count == 0 && emptySectionMarkerCount == 0);

        return new PowerRequestsSnapshot(
            timestamp,
            RequiresElevation: false,
            ErrorMessage: null,
            Entries: entries,
            RawOutput: raw,
            UnrecognizedOutput: unrecognizedOutput);
    }

    internal static (string OverrideName, string? SecondaryIdentifier) ExtractCallerTarget(
        PowerCallerType callerType,
        string rawCaller)
    {
        var trimmed = rawCaller.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return (string.Empty, null);
        }

        switch (callerType)
        {
            case PowerCallerType.Process:
            {
                var lastSlash = trimmed.LastIndexOf('\\');
                if (lastSlash >= 0 && lastSlash < trimmed.Length - 1)
                {
                    return (trimmed[(lastSlash + 1)..].Trim(), trimmed);
                }

                return (trimmed, null);
            }

            case PowerCallerType.Service:
            {
                if (TrySplitTrailingParenthetical(trimmed, out var beforeParens, out var insideParens))
                {
                    return (insideParens, beforeParens);
                }

                var lastSlash = trimmed.LastIndexOf('\\');
                if (lastSlash >= 0 && lastSlash < trimmed.Length - 1)
                {
                    return (trimmed[(lastSlash + 1)..].Trim(), trimmed);
                }

                return (trimmed, null);
            }

            case PowerCallerType.Driver:
            {
                if (TrySplitTrailingParenthetical(trimmed, out var beforeParens, out var insideParens) &&
                    LooksLikeDeviceInstanceOrPath(insideParens))
                {
                    return (beforeParens, insideParens);
                }

                if (trimmed.StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase))
                {
                    var lastSlash = trimmed.LastIndexOf('\\');
                    if (lastSlash >= 0 && lastSlash < trimmed.Length - 1)
                    {
                        return (trimmed[(lastSlash + 1)..].Trim(), trimmed);
                    }
                }

                return (trimmed, null);
            }

            default:
                return (trimmed, null);
        }
    }

    private static bool TrySplitTrailingParenthetical(string input, out string before, out string inside)
    {
        before = string.Empty;
        inside = string.Empty;

        if (!input.EndsWith(')'))
        {
            return false;
        }

        var openIndex = input.LastIndexOf(" (", StringComparison.Ordinal);
        if (openIndex <= 0)
        {
            return false;
        }

        var left = input[..openIndex].Trim();
        var inner = input[(openIndex + 2)..^1].Trim();
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(inner))
        {
            return false;
        }

        before = left;
        inside = inner;
        return true;
    }

    private static bool TryParseSectionHeader(
        string rawLine,
        string trimmed,
        int sectionOrdinal,
        bool allowOrdinalFallback,
        out PowerRequestCategory category)
    {
        category = PowerRequestCategory.Unknown;

        if (rawLine.Length > 0 && char.IsWhiteSpace(rawLine[0]))
        {
            return false;
        }

        if (trimmed.StartsWith('[') || !trimmed.EndsWith(':') || trimmed.Contains('\\') || trimmed.Contains('/'))
        {
            return false;
        }

        var label = trimmed[..^1].Trim().ToUpperInvariant();
        if (TryMapKnownCategory(label, out category))
        {
            return true;
        }

        // Niektóre wersje językowe zawierają nazwę w nawiasie, np. "EKRAN (DISPLAY)".
        if (TrySplitTrailingParenthetical(label, out var outerLabel, out var innerLabel))
        {
            if (TryMapKnownCategory(innerLabel, out category) || TryMapKnownCategory(outerLabel, out category))
            {
                return true;
            }
        }

        if (allowOrdinalFallback &&
            trimmed.Length <= 40 &&
            !trimmed.Contains('.') &&
            label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3)
        {
            category = sectionOrdinal < OrdinalCategories.Length
                ? OrdinalCategories[sectionOrdinal]
                : PowerRequestCategory.Unknown;
            return true;
        }

        return false;
    }

    private static bool TryMapKnownCategory(string upperLabel, out PowerRequestCategory category)
    {
        switch (upperLabel)
        {
            case "DISPLAY":
            case "EKRAN":
                category = PowerRequestCategory.Display;
                return true;
            case "SYSTEM":
                category = PowerRequestCategory.System;
                return true;
            case "AWAYMODE":
            case "TRYB ODDALONY":
            case "TRYB NIEOBECNOŚCI":
            case "TRYB NIEOBECNOSCI":
                category = PowerRequestCategory.AwayMode;
                return true;
            case "EXECUTION":
            case "WYKONANIE":
            case "WYKONYWANIE":
                category = PowerRequestCategory.Execution;
                return true;
            case "PERFBOOST":
                category = PowerRequestCategory.PerfBoost;
                return true;
            case "ACTIVELOCKSCREEN":
            case "AKTYWNY EKRAN BLOKADY":
                category = PowerRequestCategory.ActiveLockScreen;
                return true;
            default:
                category = PowerRequestCategory.Unknown;
                return false;
        }
    }

    private static bool TryParseCallerLine(string trimmed, out PowerCallerType callerType, out string rawCaller)
    {
        callerType = PowerCallerType.Unknown;
        rawCaller = string.Empty;

        if (!trimmed.StartsWith('['))
        {
            return false;
        }

        var closeIdx = trimmed.IndexOf(']');
        if (closeIdx <= 1)
        {
            return false;
        }

        var tag = trimmed[1..closeIdx].Trim().ToUpperInvariant();
        rawCaller = trimmed[(closeIdx + 1)..].Trim();
        if (string.IsNullOrEmpty(rawCaller))
        {
            return false;
        }

        callerType = tag switch
        {
            "PROCESS" or "PROCES" => PowerCallerType.Process,
            "SERVICE" or "USŁUGA" or "USLUGA" => PowerCallerType.Service,
            "DRIVER" or "STEROWNIK" => PowerCallerType.Driver,
            _ => PowerCallerType.Unknown
        };

        return callerType != PowerCallerType.Unknown;
    }

    private static bool LooksLikeDeviceInstanceOrPath(string value)
    {
        if (value.Contains('\\'))
        {
            return true;
        }

        return value.Contains('&') &&
               (value.Contains("VEN_", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("VID_", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("DEV_", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("FUNC_", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsEmptySectionMarker(string trimmed)
    {
        foreach (var marker in EmptySectionMarkers)
        {
            if (string.Equals(trimmed, marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsElevationHint(string text)
    {
        foreach (var marker in ElevationMarkers)
        {
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return ContainsHexErrorCode(text, "0x5") || ContainsHexErrorCode(text, "0x00000005");
    }

    private static bool ContainsHexErrorCode(string text, string hexCode)
    {
        int startIndex = 0;
        while (true)
        {
            int idx = text.IndexOf(hexCode, startIndex, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return false;
            }

            bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
            int afterIdx = idx + hexCode.Length;
            bool rightOk = afterIdx >= text.Length || !char.IsLetterOrDigit(text[afterIdx]);
            if (leftOk && rightOk)
            {
                return true;
            }

            startIndex = idx + 1;
        }
    }
}
