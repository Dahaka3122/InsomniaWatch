using System.Diagnostics.Eventing.Reader;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Services;

/// <summary>
/// Odczytuje ostatnie zdarzenia wybudzenia systemu z Dziennika Zdarzeń Windows.
/// </summary>
public sealed class WakeEventLogReader
{
    private const string WakeQueryXPath =
        "*[System[(Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1) " +
        "or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=107 or EventID=507))]] " +
        "or *[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=566] " +
        "and EventData[Data[@Name='NextSessionType']='0' and Data[@Name='PreviousSessionType']!='0']]";

    public Task<(IReadOnlyList<WakeHistoryEvent> Events, string? ErrorMessage)> ReadRecentWakeEventsAsync(
        int maxEvents,
        CancellationToken cancellationToken,
        AppLanguage language = AppLanguage.Polish)
    {
        return Task.Run(() => ReadRecentWakeEventsCore(maxEvents, cancellationToken, language), cancellationToken);
    }

    private static (IReadOnlyList<WakeHistoryEvent> Events, string? ErrorMessage) ReadRecentWakeEventsCore(
        int maxEvents,
        CancellationToken cancellationToken,
        AppLanguage language)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (maxEvents <= 0)
        {
            return (Array.Empty<WakeHistoryEvent>(), null);
        }

        var results = new List<WakeHistoryEvent>(maxEvents);
        const int maxScannedRecords = 300;
        var strings = AppStrings.For(language);

        try
        {
            var query = new EventLogQuery("System", PathType.LogName, WakeQueryXPath)
            {
                ReverseDirection = true
            };

            using var reader = new EventLogReader(query);
            int scanned = 0;

            while (results.Count < maxEvents && scanned < maxScannedRecords)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var record = reader.ReadEvent();
                if (record is null)
                {
                    break;
                }

                scanned++;

                string xml;
                try
                {
                    xml = record.ToXml();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    continue;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var parsed = WakeEventParser.ParseEventXml(xml, language);
                if (parsed is not null)
                {
                    results.Add(parsed);
                }
            }

            return (results, null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (EventLogNotFoundException)
        {
            return (Array.Empty<WakeHistoryEvent>(), strings.EventLogSystemNotFound);
        }
        catch (UnauthorizedAccessException)
        {
            return (Array.Empty<WakeHistoryEvent>(), strings.EventLogAccessDenied);
        }
        catch (EventLogException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (Array.Empty<WakeHistoryEvent>(), strings.EventLogReadError(ex.Message));
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (Array.Empty<WakeHistoryEvent>(), strings.EventLogReadError(ex.Message));
        }
    }
}
