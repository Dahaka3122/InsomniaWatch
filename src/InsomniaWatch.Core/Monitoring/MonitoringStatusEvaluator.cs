using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Monitoring;

public enum MonitoringVisualState
{
    Clear,
    Blocked,
    NeedsElevation,
    ReadError,
    UnrecognizedOutput
}

public sealed record MonitoringStatusPresentation(
    MonitoringVisualState State,
    string BadgeText,
    string TrayTooltip);

/// <summary>
/// Wyznacza stan prezentacji paska statusu oraz ikony w zasobniku na podstawie migawki <c>powercfg /requests</c>.
/// </summary>
public static class MonitoringStatusEvaluator
{
    public static MonitoringStatusPresentation Evaluate(
        PowerRequestsSnapshot snapshot,
        AppStrings strings)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(strings);

        if (snapshot.RequiresElevation)
        {
            return new MonitoringStatusPresentation(
                MonitoringVisualState.NeedsElevation,
                strings.RequiresAdminStatus,
                strings.TrayTooltipNeedsAdmin);
        }

        if (!string.IsNullOrWhiteSpace(snapshot.ErrorMessage))
        {
            return new MonitoringStatusPresentation(
                MonitoringVisualState.ReadError,
                strings.PowerCfgReadErrorStatus,
                strings.TrayTooltipReadError);
        }

        if (snapshot.UnrecognizedOutput)
        {
            return new MonitoringStatusPresentation(
                MonitoringVisualState.UnrecognizedOutput,
                strings.PowerCfgUnrecognizedOutputStatus,
                strings.TrayTooltipUnrecognizedOutput);
        }

        if (snapshot.Entries.Count == 0)
        {
            return new MonitoringStatusPresentation(
                MonitoringVisualState.Clear,
                strings.NoBlockersStatus,
                strings.TrayTooltipNoBlockers);
        }

        var firstName = snapshot.Entries[0].OverrideName;
        var tooltip = snapshot.Entries.Count == 1
            ? strings.TrayTooltipSingleBlocker(firstName)
            : strings.TrayTooltipMultipleBlockers(snapshot.Entries.Count, firstName);

        return new MonitoringStatusPresentation(
            MonitoringVisualState.Blocked,
            strings.ActiveBlockersBadge(snapshot.Entries.Count),
            tooltip);
    }
}
