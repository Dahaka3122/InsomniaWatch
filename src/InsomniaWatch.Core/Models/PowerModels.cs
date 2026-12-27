using InsomniaWatch.Core.Localization;

namespace InsomniaWatch.Core.Models;

/// <summary>
/// Kategoria żądania zasilania z raportu <c>powercfg /requests</c>.
/// </summary>
public enum PowerRequestCategory
{
    Display,
    System,
    AwayMode,
    Execution,
    PerfBoost,
    ActiveLockScreen,
    Unknown
}

/// <summary>
/// Typ obiektu utrzymującego żądanie zasilania lub wyjątek <c>requestsoverride</c>.
/// </summary>
public enum PowerCallerType
{
    Process,
    Service,
    Driver,
    Unknown
}

/// <summary>
/// Flagi żądań obsługiwane przez polecenie <c>powercfg /requestsoverride</c>.
/// </summary>
[Flags]
public enum OverrideRequestFlags
{
    None = 0,
    Display = 1,
    System = 2,
    AwayMode = 4
}

/// <summary>
/// Pojedyncze aktywne żądanie zasilania wykryte przez <c>powercfg /requests</c>.
/// </summary>
public sealed record PowerRequestEntry(
    PowerRequestCategory Category,
    PowerCallerType CallerType,
    string RawCaller,
    string OverrideName,
    string? SecondaryIdentifier,
    string? Reason)
{
    public string UniqueKey => $"{Category}|{CallerType}|{RawCaller}|{Reason}";

    public OverrideRequestFlags ToOverrideFlag() => Category switch
    {
        PowerRequestCategory.Display => OverrideRequestFlags.Display,
        PowerRequestCategory.System => OverrideRequestFlags.System,
        PowerRequestCategory.AwayMode => OverrideRequestFlags.AwayMode,
        _ => OverrideRequestFlags.None
    };

    public bool IsDirectlyOverridable => ToOverrideFlag() != OverrideRequestFlags.None;
}

/// <summary>
/// Migawka stanu aktywnych żądań zasilania z <c>powercfg /requests</c>.
/// </summary>
public sealed record PowerRequestsSnapshot(
    DateTimeOffset CapturedAt,
    bool RequiresElevation,
    string? ErrorMessage,
    IReadOnlyList<PowerRequestEntry> Entries,
    string RawOutput,
    bool UnrecognizedOutput = false);

/// <summary>
/// Pojedynczy skonfigurowany wyjątek z <c>powercfg /requestsoverride</c>.
/// </summary>
public sealed record PowerOverrideEntry(
    PowerCallerType CallerType,
    string Name,
    OverrideRequestFlags Flags)
{
    public string UniqueKey => $"{CallerType}|{Name}";
}

/// <summary>
/// Migawka skonfigurowanych wyjątków z <c>powercfg /requestsoverride</c>.
/// </summary>
public sealed record PowerOverridesSnapshot(
    DateTimeOffset CapturedAt,
    string? ErrorMessage,
    IReadOnlyList<PowerOverrideEntry> Entries,
    string RawOutput);

/// <summary>
/// Pojedyncze źródło wybudzenia z wyjścia <c>powercfg /lastwake</c>.
/// </summary>
public sealed record WakeSourceInfo(
    string Type,
    string? FriendlyName,
    string? Description,
    string? Manufacturer,
    string? InstancePath,
    IReadOnlyList<string> ExtraLines)
{
    public string GetDisplayName(string unknownFallback) =>
        !string.IsNullOrWhiteSpace(FriendlyName) ? FriendlyName :
        !string.IsNullOrWhiteSpace(Description) ? Description :
        ExtraLines.Count > 0 ? string.Join(", ", ExtraLines) :
        !string.IsNullOrWhiteSpace(Type) ? Type :
        unknownFallback;

    public string DisplayName => GetDisplayName(AppStrings.Polish.UnknownSourceFallback);
}

/// <summary>
/// Migawka wyniku <c>powercfg /lastwake</c>.
/// </summary>
public sealed record LastWakeSnapshot(
    DateTimeOffset CapturedAt,
    int WakeHistoryCount,
    int WakeSourceCount,
    IReadOnlyList<WakeSourceInfo> Sources,
    string RawOutput,
    string? ErrorMessage);

/// <summary>
/// Zdarzenie wybudzenia odczytane z Dziennika Zdarzeń systemu Windows.
/// </summary>
public sealed record WakeHistoryEvent(
    DateTimeOffset WakeTime,
    DateTimeOffset? SleepTime,
    string Provider,
    int EventId,
    string SourceSummary,
    string Details,
    string? RawSourceText = null,
    int? SourceTypeCode = null,
    int? ReasonCode = null,
    int? MonitorReasonCode = null,
    int? PreviousSessionType = null,
    int? TargetState = null,
    int? EffectiveState = null)
{
    /// <summary>
    /// Zwraca zlokalizowane podsumowanie źródła oraz szczegóły zdarzenia bez ponownego parsowania XML.
    /// </summary>
    public (string SourceSummary, string Details) FormatLocalized(AppLanguage language)
    {
        var strings = AppStrings.For(language);

        if (string.Equals(Provider, "Power-Troubleshooter", StringComparison.OrdinalIgnoreCase) && EventId == 1)
        {
            var summary = !string.IsNullOrWhiteSpace(RawSourceText)
                ? RawSourceText.Trim()
                : strings.DescribePowerTroubleshooterSourceType(SourceTypeCode);
            var details = strings.FormatPowerTroubleshooterDetails(SourceTypeCode);
            return (summary, details);
        }

        if (string.Equals(Provider, "Kernel-Power", StringComparison.OrdinalIgnoreCase))
        {
            return EventId switch
            {
                566 when PreviousSessionType.HasValue => (
                    strings.DescribeModernStandbyReason(ReasonCode ?? MonitorReasonCode),
                    strings.FormatModernStandbyDetails(ReasonCode, PreviousSessionType.Value)),
                107 => (
                    strings.WakeEvent107Summary,
                    strings.FormatTargetStateDetail(TargetState, EffectiveState)),
                507 => (
                    strings.WakeEvent507Summary,
                    strings.FormatReasonCodeDetail(ReasonCode)),
                _ => (SourceSummary, Details)
            };
        }

        return (SourceSummary, Details);
    }
}

/// <summary>
/// Aktywna aplikacja dostępna do wyboru w oknie dodawania wyjątku.
/// </summary>
public sealed record RunningAppItem(
    string ExecutableName,
    string? WindowTitle,
    int ProcessCount);

/// <summary>
/// Wynik uruchomienia polecenia zewnętrznego.
/// </summary>
public sealed record CommandExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool CancelledByUser = false,
    string? ErrorMessage = null)
{
    public bool IsSuccess => !CancelledByUser && ExitCode == 0 && string.IsNullOrEmpty(ErrorMessage);
}

/// <summary>
/// Stan konfiguracji autostartu i stałego uruchamiania z uprawnieniami administratora.
/// </summary>
public sealed record StartupConfigurationStatus(
    bool IsAutostartEnabled,
    bool IsAutostartElevatedTask,
    bool IsAlwaysRunAsAdminEnabled);
