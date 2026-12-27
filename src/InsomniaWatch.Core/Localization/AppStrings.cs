using System.Globalization;
using InsomniaWatch.Core.Commands;

namespace InsomniaWatch.Core.Localization;

/// <summary>
/// Zestaw zlokalizowanych tekstów interfejsu użytkownika i komunikatów diagnostycznych.
/// </summary>
public sealed class AppStrings
{
    public static AppStrings Polish { get; } = CreatePolish();
    public static AppStrings English { get; } = CreateEnglish();

    public static AppStrings For(AppLanguage language) => language switch
    {
        AppLanguage.English => English,
        _ => Polish
    };

    public required AppLanguage Language { get; init; }

    // Ogólne / nagłówek
    public required string AppTitle { get; init; }
    public required string AdminBadge { get; init; }
    public required string NonAdminBadge { get; init; }
    public required string CheckingStatus { get; init; }
    public required string RequiresAdminStatus { get; init; }
    public required string PowerCfgReadErrorStatus { get; init; }
    public required string PowerCfgUnrecognizedOutputStatus { get; init; }
    public required string NoBlockersStatus { get; init; }
    public required string RefreshIntervalPrefix { get; init; }
    public required string IntervalManual { get; init; }
    public required string RefreshButton { get; init; }
    public required string OptionsButton { get; init; }

    // Podpowiedź ikony w zasobniku (Tray)
    public required string TrayTooltipStarting { get; init; }
    public required string TrayTooltipNeedsAdmin { get; init; }
    public required string TrayTooltipReadError { get; init; }
    public required string TrayTooltipUnrecognizedOutput { get; init; }
    public required string TrayTooltipNoBlockers { get; init; }

    // Wspólne menu kontekstowe (2 kategorie)
    public required string MenuCategorySystem { get; init; }
    public required string MenuAddOverride { get; init; }
    public required string MenuAutostart { get; init; }
    public required string MenuAlwaysAdmin { get; init; }
    public required string MenuElevateNow { get; init; }
    public required string MenuCategoryApp { get; init; }
    public required string MenuShowWindow { get; init; }
    public required string MenuHideToTray { get; init; }
    public required string MenuRefreshNow { get; init; }
    public required string MenuRefreshInterval { get; init; }
    public required string MenuLanguage { get; init; }
    public required string MenuLanguagePolish { get; init; }
    public required string MenuLanguageEnglish { get; init; }
    public required string MenuExit { get; init; }

    // Pasek wskazówki autostartu i stałego trybu administratora
    public required string AutostartCheckbox { get; init; }
    public required string AlwaysAdminEnableButton { get; init; }
    public required string AlwaysAdminDisableButton { get; init; }
    public required string RestartAdminNowButton { get; init; }
    public required string HintNonAdmin { get; init; }
    public required string HintNonAdminAlwaysOn { get; init; }
    public required string HintAdminAlwaysOff { get; init; }
    public required string HintAdminAlwaysOn { get; init; }

    // Zakładka 1: Aktywne blokady
    public required string TabRequests { get; init; }
    public required string BtnAddOverrideSelected { get; init; }
    public required string BtnPickAppAddOverride { get; init; }
    public required string ChkShowRawRequests { get; init; }
    public required string ColCategory { get; init; }
    public required string ColType { get; init; }
    public required string ColObjectApp { get; init; }
    public required string ColReasonDetails { get; init; }
    public required string ColOverride { get; init; }
    public required string CtxAddOverride { get; init; }
    public required string CtxCopyName { get; init; }
    public required string CtxCopyPath { get; init; }
    public required string RequestsLoading { get; init; }
    public required string RequestsNeedsElevationEmpty { get; init; }
    public required string RequestsUnrecognizedOutputEmpty { get; init; }
    public required string RequestsNoBlockersEmpty { get; init; }
    public required string NoneLabel { get; init; }
    public required string CategoryOther { get; init; }

    // Zakładka 2: Historia wybudzeń
    public required string TabWakeHistory { get; init; }
    public required string GrpLastWake { get; init; }
    public required string BtnRefreshHistory { get; init; }
    public required string ChkShowRawLastWake { get; init; }
    public required string LastWakeSummaryPlaceholder { get; init; }
    public required string ColWakeSource { get; init; }
    public required string ColDescription { get; init; }
    public required string ColManufacturer { get; init; }
    public required string ColInstancePath { get; init; }
    public required string UnknownSourceFallback { get; init; }
    public required string LastWakeCountZero { get; init; }
    public required string LastWakeSourceCountZero { get; init; }
    public required string GrpWakeEvents { get; init; }
    public required string ColWakeTime { get; init; }
    public required string ColSleepTime { get; init; }
    public required string ColSourceReason { get; init; }
    public required string ColEventLog { get; init; }
    public required string ColDetails { get; init; }
    public required string NoWakeEventsEmpty { get; init; }

    // Zakładka 3: Wyjątki requestsoverride
    public required string TabOverrides { get; init; }
    public required string BtnAddOverride { get; init; }
    public required string BtnEditOverride { get; init; }
    public required string BtnDeleteOverride { get; init; }
    public required string ColName { get; init; }
    public required string ColIgnoredRequests { get; init; }
    public required string CtxEditOverride { get; init; }
    public required string CtxDeleteOverride { get; init; }
    public required string CtxCopyOverrideName { get; init; }
    public required string NoOverridesEmpty { get; init; }

    // Komunikaty okien dialogowych
    public required string DeleteOverrideTitle { get; init; }
    public required string ApplyOverrideErrorTitle { get; init; }
    public required string ApplyOverrideErrorLead { get; init; }
    public required string AutostartChangeErrorLead { get; init; }
    public required string AlwaysAdminChangeErrorLead { get; init; }
    public required string AlwaysAdminRestartPrompt { get; init; }

    // Okno dodawania/edycji wyjątku
    public required string DialogTitleAdd { get; init; }
    public required string DialogTitleEdit { get; init; }
    public required string GrpPickRunningApp { get; init; }
    public required string SearchAppsPlaceholder { get; init; }
    public required string BtnRefreshApps { get; init; }
    public required string BtnBrowseExe { get; init; }
    public required string ColProcessExe { get; init; }
    public required string ColAppWindow { get; init; }
    public required string ColInstances { get; init; }
    public required string BackgroundProcessLabel { get; init; }
    public required string GrpOverrideParams { get; init; }
    public required string LblCallerType { get; init; }
    public required string LblTargetName { get; init; }
    public required string TargetNamePlaceholder { get; init; }
    public required string BtnUseAltId { get; init; }
    public required string LblIgnoreRequests { get; init; }
    public required string ChkDisplayDesc { get; init; }
    public required string ChkSystemDesc { get; init; }
    public required string ChkAwayModeDesc { get; init; }
    public required string LblCommand { get; init; }
    public required string BtnSaveChanges { get; init; }
    public required string BtnAddException { get; init; }
    public required string BtnCancel { get; init; }
    public required string BrowseExeTitle { get; init; }
    public required string BrowseExeFilter { get; init; }
    public required string UacPromptNote { get; init; }
    public required string DefaultPickerHint { get; init; }
    public required string EditModeHint { get; init; }

    // Usługi systemowe i zdarzenia
    public required string PowerCfgStartFailed { get; init; }
    public required string PowerCfgTimeout { get; init; }
    public required string PowerCfgAdminStartFailed { get; init; }
    public required string SchTasksStartFailed { get; init; }
    public required string SchTasksTimeout { get; init; }
    public required string SchTasksAdminStartFailed { get; init; }
    public required string StartupDotNetHostNotSupported { get; init; }
    public required string PrivilegeExePathError { get; init; }
    public required string CurrentUserSidError { get; init; }
    public required string StartupExePathEmptyError { get; init; }
    public required string StartupExePathInvalidCharsError { get; init; }
    public required string StartupUserSidEmptyError { get; init; }
    public required string StartupInvalidControlCharsError { get; init; }
    public required string ScheduledTaskDescription { get; init; }
    public required string EventLogSystemNotFound { get; init; }
    public required string EventLogAccessDenied { get; init; }
    public required string WakeEvent107Summary { get; init; }
    public required string WakeEvent507Summary { get; init; }

    public string ActiveBlockersBadge(int count) => Language == AppLanguage.English
        ? $"Active blockers: {count}"
        : $"Aktywne blokady: {count}";

    public string UpdatedLabel(string time) => Language == AppLanguage.English
        ? $"Updated: {time}"
        : $"Aktualizacja: {time}";

    public string TrayTooltipSingleBlocker(string name) => Language == AppLanguage.English
        ? $"InsomniaWatch: Blocker ({name})"
        : $"InsomniaWatch: Blokada ({name})";

    public string TrayTooltipMultipleBlockers(int count, string firstName) => Language == AppLanguage.English
        ? $"InsomniaWatch: Blockers ({count}) - {firstName}"
        : $"InsomniaWatch: Blokady ({count}) - {firstName}";

    public string LastWakeSummary(int historyCount, int sourceCount) => Language == AppLanguage.English
        ? $"History entries (/lastwake): {historyCount}  |  Sources: {sourceCount}"
        : $"Wpisy historii (/lastwake): {historyCount}  |  Źródła: {sourceCount}";

    public string DeleteOverrideConfirm(string callerType, string name) => Language == AppLanguage.English
        ? $"Are you sure you want to remove the override for {callerType} \"{name}\"?"
        : $"Czy na pewno usunąć wyjątek dla {callerType} „{name}”?";

    public string NonOverridableCategoryWarning(string category) => Language == AppLanguage.English
        ? $"Note: category {category} has no direct flag in requestsoverride (the command supports DISPLAY, SYSTEM, and AWAYMODE)."
        : $"Uwaga: kategoria {category} nie ma dedykowanej flagi w requestsoverride (polecenie obsługuje DISPLAY, SYSTEM i AWAYMODE).";

    public string CommandFailedWithExitCode(int exitCode) => Language == AppLanguage.English
        ? $"Exit code: {exitCode}"
        : $"Kod wyjścia: {exitCode}";

    public string PowerCfgExitCodeError(string subcommand, int exitCode) => Language == AppLanguage.English
        ? $"Command powercfg {subcommand} failed with exit code {exitCode}."
        : $"Polecenie powercfg {subcommand} zakończyło się kodem błędu {exitCode}.";

    public string PrivilegeRestartError(string details) => Language == AppLanguage.English
        ? $"Failed to restart the application as administrator: {details}"
        : $"Nie udało się uruchomić aplikacji jako administrator: {details}";

    public string EventLogReadError(string details) => Language == AppLanguage.English
        ? $"Event Log read error: {details}"
        : $"Błąd odczytu Dziennika Zdarzeń: {details}";

    public string ScheduledTaskPathConflict(string existingPath)
    {
        if (string.IsNullOrWhiteSpace(existingPath))
        {
            return Language == AppLanguage.English
                ? "An InsomniaWatch scheduled task already exists for a different path. Update autostart explicitly before enabling permanent administrator mode."
                : "Zadanie Harmonogramu Zadań InsomniaWatch istnieje już dla innej ścieżki. Zaktualizuj autostart ręcznie przed włączeniem stałego trybu administratora.";
        }

        return Language == AppLanguage.English
            ? $"An InsomniaWatch scheduled task already exists for a different path ({existingPath}). Update autostart explicitly before enabling permanent administrator mode."
            : $"Zadanie Harmonogramu Zadań InsomniaWatch istnieje już dla innej ścieżki ({existingPath}). Zaktualizuj autostart ręcznie przed włączeniem stałego trybu administratora.";
    }

    public string ValidationErrorMessage(OverrideValidationError error) => (Language, error) switch
    {
        (AppLanguage.English, OverrideValidationError.InvalidCallerType) => "Allowed caller types are PROCESS, SERVICE, or DRIVER.",
        (AppLanguage.English, OverrideValidationError.EmptyName) => "Process, service, or driver name cannot be empty.",
        (AppLanguage.English, OverrideValidationError.NameTooLong) => $"Name cannot exceed {PowerCfgCommandBuilder.MaxTargetNameLength} characters.",
        (AppLanguage.English, OverrideValidationError.InvalidCharacters) => "Name contains invalid control characters or quotation marks.",
        (AppLanguage.English, OverrideValidationError.MissingFlags) => "Select at least one request flag (DISPLAY, SYSTEM, or AWAYMODE).",
        (_, OverrideValidationError.InvalidCallerType) => "Dozwolone typy obiektów to PROCESS, SERVICE lub DRIVER.",
        (_, OverrideValidationError.EmptyName) => "Nazwa procesu, usługi lub sterownika nie może być pusta.",
        (_, OverrideValidationError.NameTooLong) => $"Nazwa nie może przekraczać {PowerCfgCommandBuilder.MaxTargetNameLength} znaków.",
        (_, OverrideValidationError.InvalidCharacters) => "Nazwa zawiera niedozwolone znaki sterujące lub cudzysłowy.",
        (_, OverrideValidationError.MissingFlags) => "Należy wybrać co najmniej jeden typ żądania (DISPLAY, SYSTEM lub AWAYMODE).",
        _ => string.Empty
    };

    public string DescribePowerTroubleshooterSourceType(int? code) => (Language, code) switch
    {
        (AppLanguage.English, 0) => "Unknown",
        (AppLanguage.English, 1) => "Power Button",
        (AppLanguage.English, 2) => "Sleep Button",
        (AppLanguage.English, 3) => "Lid Open",
        (AppLanguage.English, 4) => "RTC / Wake Timer",
        (AppLanguage.English, 5) => "Hardware Device",
        (AppLanguage.English, 6) => "S4 Transition (Hibernate)",
        (AppLanguage.English, 7) => "Wake Timer / Fixed Feature",
        (AppLanguage.English, not null) => $"Source code {code.Value}",
        (AppLanguage.English, null) => "Unknown",
        (_, 0) => "Nieznane",
        (_, 1) => "Przycisk zasilania",
        (_, 2) => "Przycisk uśpienia",
        (_, 3) => "Otwarcie pokrywy",
        (_, 4) => "Zegar RTC / Harmonogram",
        (_, 5) => "Urządzenie sprzętowe",
        (_, 6) => "Przejście S4 (hibernacja)",
        (_, 7) => "Timer wybudzenia / funkcja stała",
        (_, not null) => $"Kod źródła {code.Value}",
        (_, null) => "Nieznane"
    };

    public string DescribeModernStandbyReason(int? code) => (Language, code) switch
    {
        (AppLanguage.English, 1) => "Power Button",
        (AppLanguage.English, 2) => "Lid Open",
        (AppLanguage.English, 4 or 12 or 32) => "User activity or input device",
        (AppLanguage.English, 8) => "Wake timer or system event",
        (AppLanguage.English, 15) => "AC/DC power source change",
        (AppLanguage.English, not null) => $"Wake transition (reason code {code.Value})",
        (AppLanguage.English, null) => "Modern Standby wake",
        (_, 1) => "Przycisk zasilania",
        (_, 2) => "Otwarcie pokrywy",
        (_, 4 or 12 or 32) => "Aktywność użytkownika lub urządzenie wejścia",
        (_, 8) => "Timer wybudzenia lub zdarzenie systemowe",
        (_, 15) => "Zmiana zasilania AC/DC",
        (_, not null) => $"Wybudzenie (kod przyczyny {code.Value})",
        (_, null) => "Wybudzenie Modern Standby"
    };

    public string FormatPowerTroubleshooterDetails(int? sourceTypeCode)
    {
        if (!sourceTypeCode.HasValue)
        {
            return Language == AppLanguage.English
                ? "Power-Troubleshooter event"
                : "Zdarzenie Power-Troubleshooter";
        }

        var label = DescribePowerTroubleshooterSourceType(sourceTypeCode);
        return Language == AppLanguage.English
            ? $"Source type: {label} (code {sourceTypeCode.Value})"
            : $"Typ źródła: {label} (kod {sourceTypeCode.Value})";
    }

    public string FormatModernStandbyDetails(int? reason, int previousSessionType) => (Language, reason) switch
    {
        (AppLanguage.English, not null) => $"Modern Standby (Reason={reason.Value}, Previous session={previousSessionType})",
        (AppLanguage.English, null) => $"Modern Standby (Previous session={previousSessionType})",
        (_, not null) => $"Modern Standby (Reason={reason.Value}, Poprzednia sesja={previousSessionType})",
        (_, null) => $"Modern Standby (Poprzednia sesja={previousSessionType})"
    };

    public string FormatReasonCodeDetail(int? code) => (Language, code) switch
    {
        (AppLanguage.English, not null) => $"Modern Standby reason code: {code.Value}",
        (AppLanguage.English, null) => "Modern Standby",
        (_, not null) => $"Kod przyczyny Modern Standby: {code.Value}",
        (_, null) => "Modern Standby"
    };

    public string FormatTargetStateDetail(int? targetState, int? effectiveState)
    {
        if (targetState.HasValue || effectiveState.HasValue)
        {
            var target = targetState?.ToString(CultureInfo.InvariantCulture) ?? "?";
            var effective = effectiveState?.ToString(CultureInfo.InvariantCulture) ?? "?";
            return Language == AppLanguage.English
                ? $"Target state: {target}, effective: {effective}"
                : $"Stan docelowy: {target}, efektywny: {effective}";
        }

        return Language == AppLanguage.English
            ? "Resumed from ACPI sleep state"
            : "Wznowienie ze stanu uśpienia ACPI";
    }

    private static AppStrings CreatePolish() => new()
    {
        Language = AppLanguage.Polish,
        AppTitle = "InsomniaWatch",
        AdminBadge = "Administrator",
        NonAdminBadge = "Bez uprawnień admina",
        CheckingStatus = "Sprawdzanie...",
        RequiresAdminStatus = "Wymaga uprawnień administratora",
        PowerCfgReadErrorStatus = "Błąd odczytu powercfg",
        PowerCfgUnrecognizedOutputStatus = "Nierozpoznany format powercfg",
        NoBlockersStatus = "Brak blokad uśpienia",
        RefreshIntervalPrefix = "Co:",
        IntervalManual = "Ręcznie",
        RefreshButton = "Odśwież",
        OptionsButton = "Opcje ▾",

        TrayTooltipStarting = "InsomniaWatch: Uruchamianie...",
        TrayTooltipNeedsAdmin = "InsomniaWatch: Wymagane uprawnienia administratora",
        TrayTooltipReadError = "InsomniaWatch: Błąd odczytu stanu zasilania",
        TrayTooltipUnrecognizedOutput = "InsomniaWatch: Nierozpoznany format wyjścia powercfg /requests",
        TrayTooltipNoBlockers = "InsomniaWatch: Brak blokad uśpienia",

        MenuCategorySystem = "System i uprawnienia",
        MenuAddOverride = "Dodaj wyjątek requestsoverride...",
        MenuAutostart = "Uruchamiaj podczas startu systemu",
        MenuAlwaysAdmin = "Zawsze uruchamiaj jako administrator",
        MenuElevateNow = "Uruchom teraz jako administrator",
        MenuCategoryApp = "Aplikacja i widok",
        MenuShowWindow = "Pokaż InsomniaWatch",
        MenuHideToTray = "Ukryj do zasobnika",
        MenuRefreshNow = "Odśwież teraz",
        MenuRefreshInterval = "Interwał odświeżania",
        MenuLanguage = "Język",
        MenuLanguagePolish = "Polski",
        MenuLanguageEnglish = "English",
        MenuExit = "Zakończ",

        AutostartCheckbox = "Uruchamiaj ze startem systemu",
        AlwaysAdminEnableButton = "Zawsze jako administrator",
        AlwaysAdminDisableButton = "Wyłącz tryb admina na stałe",
        RestartAdminNowButton = "Uruchom teraz jako admin",
        HintNonAdmin = "Wskazówka: powercfg /requests wymaga uprawnień administratora. Włącz stały tryb administratora lub uruchom teraz.",
        HintNonAdminAlwaysOn = "Stały tryb administratora jest włączony. Uruchom ponownie jako administrator, aby od razu włączyć podgląd /requests.",
        HintAdminAlwaysOff = "Wskazówka: kliknij przycisk obok, aby aplikacja przy każdym uruchomieniu startowała jako administrator.",
        HintAdminAlwaysOn = "Stały tryb administratora jest włączony (aplikacja zawsze uruchamia się jako administrator).",

        TabRequests = "Aktywne blokady (/requests)",
        BtnAddOverrideSelected = "Dodaj wyjątek dla zaznaczonego...",
        BtnPickAppAddOverride = "Wybierz apkę i dodaj wyjątek...",
        ChkShowRawRequests = "Pokaż surowy wynik powercfg /requests",
        ColCategory = "Kategoria",
        ColType = "Typ",
        ColObjectApp = "Obiekt / Aplikacja",
        ColReasonDetails = "Powód / Szczegóły",
        ColOverride = "Wyjątek",
        CtxAddOverride = "Dodaj wyjątek requestsoverride...",
        CtxCopyName = "Kopiuj nazwę do wyjątku",
        CtxCopyPath = "Kopiuj pełną ścieżkę / opis",
        RequestsLoading = "Ładowanie danych...",
        RequestsNeedsElevationEmpty = "Odczyt powercfg /requests wymaga uprawnień administratora. Kliknij „Uruchom teraz jako admin” lub „Zawsze jako administrator” powyżej.",
        RequestsUnrecognizedOutputEmpty = "Nie udało się rozpoznać formatu wyjścia powercfg /requests. Zaznacz „Pokaż surowy wynik powercfg /requests”, aby sprawdzić treść odpowiedzi.",
        RequestsNoBlockersEmpty = "Brak aktywnych blokad. Komputer może swobodnie przejść w stan uśpienia.",
        NoneLabel = "Brak",
        CategoryOther = "INNE",

        TabWakeHistory = "Historia wybudzeń (/lastwake)",
        GrpLastWake = "Ostatnie wybudzenie (powercfg /lastwake)",
        BtnRefreshHistory = "Odśwież historię",
        ChkShowRawLastWake = "Pokaż surowy wynik /lastwake",
        LastWakeSummaryPlaceholder = "Historia wybudzeń: --",
        ColWakeSource = "Źródło wybudzenia",
        ColDescription = "Opis",
        ColManufacturer = "Producent",
        ColInstancePath = "Ścieżka wystąpienia",
        UnknownSourceFallback = "Nieznane źródło",
        LastWakeCountZero = "Brak zapisanego wybudzenia od ostatniego uruchomienia systemu (Wake History Count - 0).",
        LastWakeSourceCountZero = "System nie zarejestrował konkretnego urządzenia wybudzającego (Wake Source Count - 0).",
        GrpWakeEvents = "Ostatnie wybudzenia z Dziennika Zdarzeń systemu Windows",
        ColWakeTime = "Czas wybudzenia",
        ColSleepTime = "Czas uśpienia",
        ColSourceReason = "Źródło / Przyczyna",
        ColEventLog = "Dziennik",
        ColDetails = "Szczegóły",
        NoWakeEventsEmpty = "Brak ostatnich zdarzeń wybudzenia w Dzienniku Zdarzeń System.",

        TabOverrides = "Wyjątki (requestsoverride)",
        BtnAddOverride = "Dodaj wyjątek...",
        BtnEditOverride = "Edytuj...",
        BtnDeleteOverride = "Usuń zaznaczony",
        ColName = "Nazwa",
        ColIgnoredRequests = "Ignorowane żądania",
        CtxEditOverride = "Edytuj wyjątek...",
        CtxDeleteOverride = "Usuń wyjątek",
        CtxCopyOverrideName = "Kopiuj nazwę",
        NoOverridesEmpty = "Brak skonfigurowanych wyjątków powercfg /requestsoverride.",

        DeleteOverrideTitle = "Usuwanie wyjątku requestsoverride",
        ApplyOverrideErrorTitle = "Błąd powercfg",
        ApplyOverrideErrorLead = "Nie udało się zapisać wyjątku powercfg /requestsoverride.",
        AutostartChangeErrorLead = "Nie udało się zmienić ustawienia autostartu systemu.",
        AlwaysAdminChangeErrorLead = "Nie udało się zapisać stałego trybu administratora.",
        AlwaysAdminRestartPrompt = "Włączono stałe uruchamianie jako administrator.\n\nCzy chcesz teraz ponownie uruchomić InsomniaWatch jako administrator?",

        DialogTitleAdd = "Dodaj wyjątek requestsoverride",
        DialogTitleEdit = "Edytuj wyjątek requestsoverride",
        GrpPickRunningApp = "Wybierz uruchomioną aplikację lub plik .exe",
        SearchAppsPlaceholder = "Filtruj aplikacje (np. chrome.exe, spotify.exe, tytuł okna)...",
        BtnRefreshApps = "Odśwież listę",
        BtnBrowseExe = "Przeglądaj .exe...",
        ColProcessExe = "Proces (.exe)",
        ColAppWindow = "Okno aplikacji",
        ColInstances = "Instancje",
        BackgroundProcessLabel = "(proces w tle)",
        GrpOverrideParams = "Parametry polecenia powercfg /requestsoverride",
        LblCallerType = "Typ obiektu:",
        LblTargetName = "Nazwa:",
        TargetNamePlaceholder = "np. chrome.exe, wuauserv lub nazwa sterownika",
        BtnUseAltId = "Użyj ID / ścieżki",
        LblIgnoreRequests = "Ignoruj żądania:",
        ChkDisplayDesc = "DISPLAY (wygaszanie ekranu)",
        ChkSystemDesc = "SYSTEM (uśpienie)",
        ChkAwayModeDesc = "AWAYMODE (tryb oddalony)",
        LblCommand = "Polecenie:",
        BtnSaveChanges = "Zapisz zmiany",
        BtnAddException = "Dodaj wyjątek",
        BtnCancel = "Anuluj",
        BrowseExeTitle = "Wybierz plik wykonywalny aplikacji",
        BrowseExeFilter = "Pliki wykonywalne (*.exe)|*.exe|Wszystkie pliki (*.*)|*.*",
        UacPromptNote = "Zastosowanie wyjątku wyświetli jednorazowe okno UAC z prośbą o uprawnienia administratora.",
        DefaultPickerHint = "Wskazówka: dla aplikacji z listy powyżej automatycznie używana jest nazwa pliku .exe.",
        EditModeHint = "Edytujesz flagi istniejącego wyjątku. Aby zmienić typ lub nazwę, usuń ten wpis i dodaj nowy.",

        PowerCfgStartFailed = "Nie udało się uruchomić procesu powercfg.exe.",
        PowerCfgTimeout = "Przekroczono limit czasu wykonania powercfg.exe.",
        PowerCfgAdminStartFailed = "Nie udało się uruchomić powercfg.exe z uprawnieniami administratora.",
        SchTasksStartFailed = "Nie udało się uruchomić schtasks.exe.",
        SchTasksTimeout = "Przekroczono limit czasu wykonania schtasks.exe.",
        SchTasksAdminStartFailed = "Nie udało się uruchomić schtasks.exe jako administrator.",
        StartupDotNetHostNotSupported = "Opcje autostartu i trybu administratora wymagają zbudowanego pliku InsomniaWatch.exe (nie można ich zapisać dla hosta dotnet.exe).",
        PrivilegeExePathError = "Nie udało się ustalić ścieżki pliku wykonywalnego aplikacji.",
        CurrentUserSidError = "Nie udało się odczytać identyfikatora SID bieżącego użytkownika.",
        StartupExePathEmptyError = "Ścieżka pliku wykonywalnego nie może być pusta.",
        StartupExePathInvalidCharsError = "Ścieżka pliku wykonywalnego zawiera niedozwolone znaki.",
        StartupUserSidEmptyError = "Identyfikator SID użytkownika nie może być pusty.",
        StartupInvalidControlCharsError = "Wartość zawiera niedozwolone znaki sterujące.",
        ScheduledTaskDescription = "Uruchamia InsomniaWatch przy logowaniu użytkownika z uprawnieniami administratora.",
        EventLogSystemNotFound = "Nie znaleziono dziennika zdarzeń System.",
        EventLogAccessDenied = "Brak uprawnień do odczytu Dziennika Zdarzeń System.",
        WakeEvent107Summary = "Wybudzenie ze stanu uśpienia",
        WakeEvent507Summary = "Wyjście z trybu Modern Standby"
    };

    private static AppStrings CreateEnglish() => new()
    {
        Language = AppLanguage.English,
        AppTitle = "InsomniaWatch",
        AdminBadge = "Administrator",
        NonAdminBadge = "Standard user",
        CheckingStatus = "Checking...",
        RequiresAdminStatus = "Administrator rights required",
        PowerCfgReadErrorStatus = "powercfg read error",
        PowerCfgUnrecognizedOutputStatus = "Unrecognized powercfg output",
        NoBlockersStatus = "No sleep blockers",
        RefreshIntervalPrefix = "Every:",
        IntervalManual = "Manual",
        RefreshButton = "Refresh",
        OptionsButton = "Options ▾",

        TrayTooltipStarting = "InsomniaWatch: Starting...",
        TrayTooltipNeedsAdmin = "InsomniaWatch: Administrator rights required",
        TrayTooltipReadError = "InsomniaWatch: Power state read error",
        TrayTooltipUnrecognizedOutput = "InsomniaWatch: Unrecognized powercfg /requests output",
        TrayTooltipNoBlockers = "InsomniaWatch: No sleep blockers",

        MenuCategorySystem = "System & Permissions",
        MenuAddOverride = "Add requestsoverride exception...",
        MenuAutostart = "Start with Windows",
        MenuAlwaysAdmin = "Always run as administrator",
        MenuElevateNow = "Restart as administrator now",
        MenuCategoryApp = "Application & View",
        MenuShowWindow = "Show InsomniaWatch",
        MenuHideToTray = "Hide to tray",
        MenuRefreshNow = "Refresh now",
        MenuRefreshInterval = "Refresh interval",
        MenuLanguage = "Language",
        MenuLanguagePolish = "Polski",
        MenuLanguageEnglish = "English",
        MenuExit = "Exit",

        AutostartCheckbox = "Start with Windows",
        AlwaysAdminEnableButton = "Always as administrator",
        AlwaysAdminDisableButton = "Disable permanent admin",
        RestartAdminNowButton = "Run as admin now",
        HintNonAdmin = "Tip: powercfg /requests requires administrator rights. Enable permanent admin mode or restart elevated now.",
        HintNonAdminAlwaysOn = "Permanent administrator mode is enabled. Restart as administrator now to enable live /requests monitoring.",
        HintAdminAlwaysOff = "Tip: click the button on the right to always launch this application as administrator.",
        HintAdminAlwaysOn = "Permanent administrator mode is enabled (the application always launches as administrator).",

        TabRequests = "Active Blockers (/requests)",
        BtnAddOverrideSelected = "Add override for selected...",
        BtnPickAppAddOverride = "Pick app & add override...",
        ChkShowRawRequests = "Show raw powercfg /requests output",
        ColCategory = "Category",
        ColType = "Type",
        ColObjectApp = "Object / Application",
        ColReasonDetails = "Reason / Details",
        ColOverride = "Override",
        CtxAddOverride = "Add requestsoverride exception...",
        CtxCopyName = "Copy override target name",
        CtxCopyPath = "Copy full path / details",
        RequestsLoading = "Loading data...",
        RequestsNeedsElevationEmpty = "Reading powercfg /requests requires administrator rights. Click \"Run as admin now\" or \"Always as administrator\" above.",
        RequestsUnrecognizedOutputEmpty = "Could not recognize the powercfg /requests output format. Check \"Show raw powercfg /requests output\" below to inspect the raw response.",
        RequestsNoBlockersEmpty = "No active blockers. Your computer can enter sleep mode normally.",
        NoneLabel = "None",
        CategoryOther = "OTHER",

        TabWakeHistory = "Wake History (/lastwake)",
        GrpLastWake = "Last Wake (powercfg /lastwake)",
        BtnRefreshHistory = "Refresh history",
        ChkShowRawLastWake = "Show raw /lastwake output",
        LastWakeSummaryPlaceholder = "Wake history: --",
        ColWakeSource = "Wake Source",
        ColDescription = "Description",
        ColManufacturer = "Manufacturer",
        ColInstancePath = "Instance Path",
        UnknownSourceFallback = "Unknown source",
        LastWakeCountZero = "No wake transition recorded since last system boot (Wake History Count - 0).",
        LastWakeSourceCountZero = "Windows did not record a specific wake source device (Wake Source Count - 0).",
        GrpWakeEvents = "Recent Wake Events (Windows Event Log)",
        ColWakeTime = "Wake Time",
        ColSleepTime = "Sleep Time",
        ColSourceReason = "Source / Reason",
        ColEventLog = "Event Log",
        ColDetails = "Details",
        NoWakeEventsEmpty = "No recent wake events found in the Windows System Event Log.",

        TabOverrides = "Overrides (requestsoverride)",
        BtnAddOverride = "Add override...",
        BtnEditOverride = "Edit...",
        BtnDeleteOverride = "Remove selected",
        ColName = "Name",
        ColIgnoredRequests = "Ignored Requests",
        CtxEditOverride = "Edit override...",
        CtxDeleteOverride = "Remove override",
        CtxCopyOverrideName = "Copy name",
        NoOverridesEmpty = "No powercfg /requestsoverride exceptions configured.",

        DeleteOverrideTitle = "Remove requestsoverride exception",
        ApplyOverrideErrorTitle = "powercfg Error",
        ApplyOverrideErrorLead = "Failed to save powercfg /requestsoverride exception.",
        AutostartChangeErrorLead = "Failed to change Windows startup setting.",
        AlwaysAdminChangeErrorLead = "Failed to save permanent administrator mode.",
        AlwaysAdminRestartPrompt = "Permanent administrator mode is now enabled.\n\nDo you want to restart InsomniaWatch as administrator now?",

        DialogTitleAdd = "Add requestsoverride exception",
        DialogTitleEdit = "Edit requestsoverride exception",
        GrpPickRunningApp = "Choose a running application or .exe file",
        SearchAppsPlaceholder = "Filter applications (e.g. chrome.exe, spotify.exe, window title)...",
        BtnRefreshApps = "Refresh list",
        BtnBrowseExe = "Browse .exe...",
        ColProcessExe = "Process (.exe)",
        ColAppWindow = "Application Window",
        ColInstances = "Instances",
        BackgroundProcessLabel = "(background process)",
        GrpOverrideParams = "powercfg /requestsoverride Command Parameters",
        LblCallerType = "Caller type:",
        LblTargetName = "Name:",
        TargetNamePlaceholder = "e.g. chrome.exe, wuauserv, or driver name",
        BtnUseAltId = "Use ID / path",
        LblIgnoreRequests = "Ignore requests:",
        ChkDisplayDesc = "DISPLAY (turn off display)",
        ChkSystemDesc = "SYSTEM (system sleep)",
        ChkAwayModeDesc = "AWAYMODE (away mode)",
        LblCommand = "Command:",
        BtnSaveChanges = "Save changes",
        BtnAddException = "Add override",
        BtnCancel = "Cancel",
        BrowseExeTitle = "Select application executable",
        BrowseExeFilter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
        UacPromptNote = "Applying this override will show a one-time UAC administrator prompt.",
        DefaultPickerHint = "Tip: selecting an application above automatically fills in its .exe filename.",
        EditModeHint = "You are editing flags for an existing override. To change the caller type or name, remove this entry and add a new one.",

        PowerCfgStartFailed = "Failed to start powercfg.exe.",
        PowerCfgTimeout = "powercfg.exe timed out.",
        PowerCfgAdminStartFailed = "Failed to launch powercfg.exe as administrator.",
        SchTasksStartFailed = "Failed to start schtasks.exe.",
        SchTasksTimeout = "schtasks.exe timed out.",
        SchTasksAdminStartFailed = "Failed to launch schtasks.exe as administrator.",
        StartupDotNetHostNotSupported = "Autostart and permanent administrator options require a built InsomniaWatch.exe binary (cannot be configured for the dotnet.exe host).",
        PrivilegeExePathError = "Could not determine the application executable path.",
        CurrentUserSidError = "Could not read the current user's security identifier (SID).",
        StartupExePathEmptyError = "Executable path cannot be empty.",
        StartupExePathInvalidCharsError = "Executable path contains invalid characters.",
        StartupUserSidEmptyError = "User security identifier (SID) cannot be empty.",
        StartupInvalidControlCharsError = "Value contains invalid control characters.",
        ScheduledTaskDescription = "Launches InsomniaWatch at user logon with administrator privileges.",
        EventLogSystemNotFound = "System Event Log could not be found.",
        EventLogAccessDenied = "Insufficient permissions to read the System Event Log.",
        WakeEvent107Summary = "Resumed from sleep",
        WakeEvent507Summary = "Exited Modern Standby"
    };
}
