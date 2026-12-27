using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Monitoring;

namespace InsomniaWatch.Tests;

public sealed class MonitoringLogicTests
{
    private static readonly DateTimeOffset FixedTime = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void OverrideMatcher_ReturnsNone_WhenOverridesSnapshotIsNullOrEmpty()
    {
        var request = CreateRequest(PowerCallerType.Process, "chrome.exe", @"\Device\HarddiskVolume3\chrome.exe");

        Assert.Equal(OverrideMatch.None, OverrideMatcher.Match(request, null));

        var emptySnapshot = new PowerOverridesSnapshot(FixedTime, null, Array.Empty<PowerOverrideEntry>(), string.Empty);
        Assert.Equal(OverrideMatch.None, OverrideMatcher.Match(request, emptySnapshot));
    }

    [Fact]
    public void OverrideMatcher_PrefersPrimaryNameAndCombinesPrimaryAndSecondaryFlags()
    {
        var request = CreateRequest(
            PowerCallerType.Driver,
            "Realtek High Definition Audio",
            @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897");

        var overrides = new PowerOverridesSnapshot(
            FixedTime,
            null,
            [
                new PowerOverrideEntry(PowerCallerType.Process, "Realtek High Definition Audio", OverrideRequestFlags.AwayMode),
                new PowerOverrideEntry(PowerCallerType.Driver, @"hdaudio\func_01&ven_10ec&dev_0897", OverrideRequestFlags.Display),
                new PowerOverrideEntry(PowerCallerType.Driver, "realtek high definition audio", OverrideRequestFlags.System)
            ],
            string.Empty);

        var match = OverrideMatcher.Match(request, overrides);

        Assert.Equal("realtek high definition audio", match.PreferredTargetName);
        Assert.Equal(OverrideRequestFlags.Display | OverrideRequestFlags.System, match.CombinedFlags);
    }

    [Fact]
    public void OverrideMatcher_FallsBackToSecondaryIdentifier_WhenOnlySecondaryMatches()
    {
        var request = CreateRequest(
            PowerCallerType.Service,
            "wuauserv",
            @"\Device\HarddiskVolume3\Windows\System32\svchost.exe");

        var overrides = new PowerOverridesSnapshot(
            FixedTime,
            null,
            [
                new PowerOverrideEntry(PowerCallerType.Service, @"\Device\HarddiskVolume3\Windows\System32\svchost.exe", OverrideRequestFlags.System)
            ],
            string.Empty);

        var match = OverrideMatcher.Match(request, overrides);

        Assert.Equal(@"\Device\HarddiskVolume3\Windows\System32\svchost.exe", match.PreferredTargetName);
        Assert.Equal(OverrideRequestFlags.System, match.CombinedFlags);
    }

    [Fact]
    public void MonitoringStatusEvaluator_MapsAllSnapshotStatesCorrectly()
    {
        var strings = AppStrings.English;

        var needsAdmin = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(FixedTime, RequiresElevation: true, ErrorMessage: null, Array.Empty<PowerRequestEntry>(), string.Empty),
            strings);
        Assert.Equal(MonitoringVisualState.NeedsElevation, needsAdmin.State);
        Assert.Equal(strings.RequiresAdminStatus, needsAdmin.BadgeText);
        Assert.Equal(strings.TrayTooltipNeedsAdmin, needsAdmin.TrayTooltip);

        var readError = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(FixedTime, RequiresElevation: false, ErrorMessage: "powercfg failed", Array.Empty<PowerRequestEntry>(), string.Empty),
            strings);
        Assert.Equal(MonitoringVisualState.ReadError, readError.State);
        Assert.Equal(strings.PowerCfgReadErrorStatus, readError.BadgeText);
        Assert.Equal(strings.TrayTooltipReadError, readError.TrayTooltip);

        var unrecognized = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(FixedTime, RequiresElevation: false, ErrorMessage: null, Array.Empty<PowerRequestEntry>(), "unexpected", UnrecognizedOutput: true),
            strings);
        Assert.Equal(MonitoringVisualState.UnrecognizedOutput, unrecognized.State);
        Assert.Equal(strings.PowerCfgUnrecognizedOutputStatus, unrecognized.BadgeText);
        Assert.Equal(strings.TrayTooltipUnrecognizedOutput, unrecognized.TrayTooltip);

        var clear = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(FixedTime, RequiresElevation: false, ErrorMessage: null, Array.Empty<PowerRequestEntry>(), "DISPLAY:\r\nNone."),
            strings);
        Assert.Equal(MonitoringVisualState.Clear, clear.State);
        Assert.Equal(strings.NoBlockersStatus, clear.BadgeText);
        Assert.Equal(strings.TrayTooltipNoBlockers, clear.TrayTooltip);

        var singleBlocker = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(
                FixedTime,
                RequiresElevation: false,
                ErrorMessage: null,
                [CreateRequest(PowerCallerType.Process, "chrome.exe", null)],
                string.Empty),
            strings);
        Assert.Equal(MonitoringVisualState.Blocked, singleBlocker.State);
        Assert.Equal(strings.ActiveBlockersBadge(1), singleBlocker.BadgeText);
        Assert.Equal(strings.TrayTooltipSingleBlocker("chrome.exe"), singleBlocker.TrayTooltip);

        var multipleBlockers = MonitoringStatusEvaluator.Evaluate(
            new PowerRequestsSnapshot(
                FixedTime,
                RequiresElevation: false,
                ErrorMessage: null,
                [
                    CreateRequest(PowerCallerType.Process, "chrome.exe", null),
                    CreateRequest(PowerCallerType.Process, "spotify.exe", null)
                ],
                string.Empty),
            strings);
        Assert.Equal(MonitoringVisualState.Blocked, multipleBlockers.State);
        Assert.Equal(strings.ActiveBlockersBadge(2), multipleBlockers.BadgeText);
        Assert.Equal(strings.TrayTooltipMultipleBlockers(2, "chrome.exe"), multipleBlockers.TrayTooltip);
    }

    private static PowerRequestEntry CreateRequest(PowerCallerType callerType, string overrideName, string? secondaryId) =>
        new(
            PowerRequestCategory.System,
            callerType,
            secondaryId ?? overrideName,
            overrideName,
            secondaryId,
            Reason: null);
}
