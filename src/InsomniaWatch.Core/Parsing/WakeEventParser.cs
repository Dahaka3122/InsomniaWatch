using System.Globalization;
using System.Text;
using System.Xml;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Parsing;

/// <summary>
/// Parser XML zdarzeń wybudzenia z Dziennika Zdarzeń systemu Windows.
/// </summary>
public static class WakeEventParser
{
    public const string PowerTroubleshooterProvider = "Microsoft-Windows-Power-Troubleshooter";
    public const string KernelPowerProvider = "Microsoft-Windows-Kernel-Power";

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true
    };

    private enum DataFieldKind
    {
        None,
        SleepTime,
        WakeTime,
        WakeSourceText,
        WakeSourceType,
        PreviousSessionType,
        NextSessionType,
        Reason,
        MonitorReason,
        PreviousSessionDurationInUs,
        TargetState,
        EffectiveState
    }

    public static WakeHistoryEvent? ParseEventXml(string xml, AppLanguage language = AppLanguage.Polish)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        string? provider = null;
        string? eventIdStr = null;
        string? timeCreatedStr = null;

        string? sleepTimeRaw = null;
        string? wakeTimeRaw = null;
        string? wakeSourceText = null;
        string? wakeSourceTypeRaw = null;
        string? previousSessionTypeRaw = null;
        string? nextSessionTypeRaw = null;
        string? reasonRaw = null;
        string? monitorReasonRaw = null;
        string? durationUsRaw = null;
        string? targetStateRaw = null;
        string? effectiveStateRaw = null;

        try
        {
            using var stringReader = new StringReader(xml);
            using var reader = XmlReader.Create(stringReader, ReaderSettings);

            bool hasSystem = false;
            bool seenSystem = false;
            bool seenEventData = false;
            bool inSystem = false;
            bool inEventData = false;
            bool capturingEventId = false;
            DataFieldKind activeDataField = DataFieldKind.None;
            StringBuilder? textBuffer = null;

            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        if (reader.Depth == 1)
                        {
                            capturingEventId = false;
                            activeDataField = DataFieldKind.None;
                            inSystem = false;
                            inEventData = false;

                            if (reader.LocalName == "System" && !seenSystem)
                            {
                                seenSystem = true;
                                hasSystem = true;
                                inSystem = !reader.IsEmptyElement;
                            }
                            else if (reader.LocalName == "EventData" && !seenEventData)
                            {
                                seenEventData = true;
                                inEventData = !reader.IsEmptyElement;
                            }
                        }
                        else if (inSystem && reader.Depth == 2)
                        {
                            if (reader.LocalName == "Provider")
                            {
                                provider ??= reader.GetAttribute("Name") ?? string.Empty;
                            }
                            else if (reader.LocalName == "TimeCreated")
                            {
                                timeCreatedStr ??= reader.GetAttribute("SystemTime");
                            }
                            else if (reader.LocalName == "EventID" && eventIdStr is null && !reader.IsEmptyElement)
                            {
                                capturingEventId = true;
                                eventIdStr = string.Empty;
                                textBuffer?.Clear();
                            }
                        }
                        else if (inEventData && reader.Depth == 2 && reader.LocalName == "Data")
                        {
                            var fieldKind = MapDataFieldKind(reader.GetAttribute("Name"));
                            if (fieldKind != DataFieldKind.None)
                            {
                                // Reset value on duplicate <Data Name="..."> so last value wins, matching dictionary semantics.
                                ref string? slot = ref GetFieldRef(
                                    fieldKind,
                                    ref sleepTimeRaw,
                                    ref wakeTimeRaw,
                                    ref wakeSourceText,
                                    ref wakeSourceTypeRaw,
                                    ref previousSessionTypeRaw,
                                    ref nextSessionTypeRaw,
                                    ref reasonRaw,
                                    ref monitorReasonRaw,
                                    ref durationUsRaw,
                                    ref targetStateRaw,
                                    ref effectiveStateRaw);
                                slot = string.Empty;

                                if (!reader.IsEmptyElement)
                                {
                                    activeDataField = fieldKind;
                                    textBuffer?.Clear();
                                }
                            }
                        }
                        break;

                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                    case XmlNodeType.SignificantWhitespace:
                        if (capturingEventId)
                        {
                            if (string.IsNullOrEmpty(eventIdStr) && (textBuffer is null || textBuffer.Length == 0))
                            {
                                eventIdStr = reader.Value;
                            }
                            else
                            {
                                textBuffer ??= new StringBuilder();
                                if (textBuffer.Length == 0 && !string.IsNullOrEmpty(eventIdStr))
                                {
                                    textBuffer.Append(eventIdStr);
                                }

                                textBuffer.Append(reader.Value);
                                eventIdStr = textBuffer.ToString();
                            }
                        }
                        else if (activeDataField != DataFieldKind.None)
                        {
                            AppendDataText(
                                activeDataField,
                                reader.Value,
                                ref textBuffer,
                                ref sleepTimeRaw,
                                ref wakeTimeRaw,
                                ref wakeSourceText,
                                ref wakeSourceTypeRaw,
                                ref previousSessionTypeRaw,
                                ref nextSessionTypeRaw,
                                ref reasonRaw,
                                ref monitorReasonRaw,
                                ref durationUsRaw,
                                ref targetStateRaw,
                                ref effectiveStateRaw);
                        }
                        break;

                    case XmlNodeType.EndElement:
                        if (reader.Depth == 1)
                        {
                            inSystem = false;
                            inEventData = false;
                            capturingEventId = false;
                            activeDataField = DataFieldKind.None;
                        }
                        else if (reader.Depth == 2)
                        {
                            capturingEventId = false;
                            activeDataField = DataFieldKind.None;
                        }
                        break;
                }
            }

            if (!hasSystem)
            {
                return null;
            }
        }
        catch
        {
            return null;
        }

        if (!int.TryParse(eventIdStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var eventId))
        {
            return null;
        }

        provider ??= string.Empty;
        var eventTime = TryParseTimestamp(timeCreatedStr) ?? DateTimeOffset.Now;

        WakeHistoryEvent? rawEvent = null;
        if (string.Equals(provider, PowerTroubleshooterProvider, StringComparison.OrdinalIgnoreCase) && eventId == 1)
        {
            rawEvent = CreatePowerTroubleshooterEvent(
                eventTime,
                sleepTimeRaw,
                wakeTimeRaw,
                wakeSourceText,
                TryParseInt(wakeSourceTypeRaw));
        }
        else if (string.Equals(provider, KernelPowerProvider, StringComparison.OrdinalIgnoreCase))
        {
            rawEvent = eventId switch
            {
                566 => CreateKernelPower566Event(
                    eventTime,
                    TryParseInt(previousSessionTypeRaw),
                    TryParseInt(nextSessionTypeRaw),
                    TryParseInt(reasonRaw),
                    TryParseInt(monitorReasonRaw),
                    TryParseLong(durationUsRaw)),
                107 => new WakeHistoryEvent(
                    eventTime,
                    SleepTime: null,
                    Provider: "Kernel-Power",
                    EventId: 107,
                    SourceSummary: string.Empty,
                    Details: string.Empty,
                    TargetState: TryParseInt(targetStateRaw),
                    EffectiveState: TryParseInt(effectiveStateRaw)),
                507 => new WakeHistoryEvent(
                    eventTime,
                    SleepTime: null,
                    Provider: "Kernel-Power",
                    EventId: 507,
                    SourceSummary: string.Empty,
                    Details: string.Empty,
                    ReasonCode: TryParseInt(reasonRaw)),
                _ => null
            };
        }

        if (rawEvent is null)
        {
            return null;
        }

        var (summary, details) = rawEvent.FormatLocalized(language);
        return rawEvent with { SourceSummary = summary, Details = details };
    }

    private static WakeHistoryEvent CreatePowerTroubleshooterEvent(
        DateTimeOffset eventTime,
        string? sleepRaw,
        string? wakeRaw,
        string? sourceText,
        int? sourceTypeCode)
    {
        var sleepTime = TryParseTimestamp(sleepRaw);
        var wakeTime = TryParseTimestamp(wakeRaw) ?? eventTime;
        var trimmedSource = string.IsNullOrWhiteSpace(sourceText) ? null : sourceText.Trim();

        return new WakeHistoryEvent(
            wakeTime,
            sleepTime,
            Provider: "Power-Troubleshooter",
            EventId: 1,
            SourceSummary: string.Empty,
            Details: string.Empty,
            RawSourceText: trimmedSource,
            SourceTypeCode: sourceTypeCode);
    }

    private static WakeHistoryEvent? CreateKernelPower566Event(
        DateTimeOffset eventTime,
        int? previousSessionType,
        int? nextSessionType,
        int? reason,
        int? monitorReason,
        long? durationUs)
    {
        // Zdarzenie 566 rejestruje oba kierunki przejść; interesują nas wyłącznie powroty do sesji aktywnej (NextSessionType == 0).
        if (nextSessionType != 0 || previousSessionType is null or 0)
        {
            return null;
        }

        DateTimeOffset? sleepTime = null;
        if (durationUs is > 0)
        {
            long maxTicks = Math.Min(eventTime.Ticks, eventTime.UtcTicks);
            if (durationUs.Value <= maxTicks / 10)
            {
                sleepTime = eventTime - TimeSpan.FromTicks(durationUs.Value * 10);
            }
        }

        return new WakeHistoryEvent(
            eventTime,
            sleepTime,
            Provider: "Kernel-Power",
            EventId: 566,
            SourceSummary: string.Empty,
            Details: string.Empty,
            ReasonCode: reason,
            MonitorReasonCode: monitorReason,
            PreviousSessionType: previousSessionType.Value);
    }

    private static DataFieldKind MapDataFieldKind(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return DataFieldKind.None;
        }

        if (string.Equals(name, "SleepTime", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.SleepTime;
        if (string.Equals(name, "WakeTime", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.WakeTime;
        if (string.Equals(name, "WakeSourceText", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.WakeSourceText;
        if (string.Equals(name, "WakeSourceType", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.WakeSourceType;
        if (string.Equals(name, "PreviousSessionType", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.PreviousSessionType;
        if (string.Equals(name, "NextSessionType", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.NextSessionType;
        if (string.Equals(name, "Reason", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.Reason;
        if (string.Equals(name, "MonitorReason", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.MonitorReason;
        if (string.Equals(name, "PreviousSessionDurationInUs", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.PreviousSessionDurationInUs;
        if (string.Equals(name, "TargetState", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.TargetState;
        if (string.Equals(name, "EffectiveState", StringComparison.OrdinalIgnoreCase)) return DataFieldKind.EffectiveState;
        return DataFieldKind.None;
    }

    private static void AppendDataText(
        DataFieldKind fieldKind,
        string chunk,
        ref StringBuilder? textBuffer,
        ref string? sleepTimeRaw,
        ref string? wakeTimeRaw,
        ref string? wakeSourceText,
        ref string? wakeSourceTypeRaw,
        ref string? previousSessionTypeRaw,
        ref string? nextSessionTypeRaw,
        ref string? reasonRaw,
        ref string? monitorReasonRaw,
        ref string? durationUsRaw,
        ref string? targetStateRaw,
        ref string? effectiveStateRaw)
    {
        ref string? target = ref GetFieldRef(
            fieldKind,
            ref sleepTimeRaw,
            ref wakeTimeRaw,
            ref wakeSourceText,
            ref wakeSourceTypeRaw,
            ref previousSessionTypeRaw,
            ref nextSessionTypeRaw,
            ref reasonRaw,
            ref monitorReasonRaw,
            ref durationUsRaw,
            ref targetStateRaw,
            ref effectiveStateRaw);

        if (string.IsNullOrEmpty(target) && (textBuffer is null || textBuffer.Length == 0))
        {
            target = chunk;
            return;
        }

        textBuffer ??= new StringBuilder();
        if (textBuffer.Length == 0 && !string.IsNullOrEmpty(target))
        {
            textBuffer.Append(target);
        }

        textBuffer.Append(chunk);
        target = textBuffer.ToString();
    }

    private static ref string? GetFieldRef(
        DataFieldKind fieldKind,
        ref string? sleepTimeRaw,
        ref string? wakeTimeRaw,
        ref string? wakeSourceText,
        ref string? wakeSourceTypeRaw,
        ref string? previousSessionTypeRaw,
        ref string? nextSessionTypeRaw,
        ref string? reasonRaw,
        ref string? monitorReasonRaw,
        ref string? durationUsRaw,
        ref string? targetStateRaw,
        ref string? effectiveStateRaw)
    {
        switch (fieldKind)
        {
            case DataFieldKind.SleepTime: return ref sleepTimeRaw;
            case DataFieldKind.WakeTime: return ref wakeTimeRaw;
            case DataFieldKind.WakeSourceText: return ref wakeSourceText;
            case DataFieldKind.WakeSourceType: return ref wakeSourceTypeRaw;
            case DataFieldKind.PreviousSessionType: return ref previousSessionTypeRaw;
            case DataFieldKind.NextSessionType: return ref nextSessionTypeRaw;
            case DataFieldKind.Reason: return ref reasonRaw;
            case DataFieldKind.MonitorReason: return ref monitorReasonRaw;
            case DataFieldKind.PreviousSessionDurationInUs: return ref durationUsRaw;
            case DataFieldKind.TargetState: return ref targetStateRaw;
            default: return ref effectiveStateRaw;
        }
    }

    private static DateTimeOffset? TryParseTimestamp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (DateTimeOffset.TryParse(
                raw,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dto))
        {
            return dto.ToLocalTime();
        }

        return null;
    }

    private static int? TryParseInt(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val)
            ? val
            : null;

    private static long? TryParseLong(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val)
            ? val
            : null;
}
