using System.Runtime.InteropServices;
using System.Text;
using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Services;
using Microsoft.Win32;

namespace InsomniaWatch.UI;

/// <summary>
/// Główne okno aplikacji InsomniaWatch wraz z obsługą ikony w zasobniku systemowym.
/// </summary>
public sealed class MainForm : Form
{
    private const int TrayHiddenPollMinMs = 10_000;
    private const int MaxTrayTooltipLength = 63;
    private const int BaseMinWidth = 1100;
    private const int BaseMinHeight = 600;

    private static readonly int[] PollIntervalValuesMs = [3000, 5000, 10_000, 30_000, 0];

    private readonly PowerCfgClient _powerCfgClient = new();
    private readonly WakeEventLogReader _wakeEventReader = new();
    private readonly StartupIntegrationService _startupService = new();
    private readonly LanguagePreferenceService _languageService = new();
    private readonly SingleInstanceGuard _singleInstanceGuard;
    private readonly AppPalette _palette;
    private readonly TrayIconSet _trayIcons = new();
    private readonly bool _isAdmin;
    private readonly bool _startMinimized;

    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly CancellationToken _lifetimeToken;
    private readonly List<IDisposable> _ownedResources = [];
    private readonly List<(Label Label, Control Host)> _emptyStateLabels = [];

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _appContextMenu;
    private readonly ToolStripLabel _menuCategorySystemLabel;
    private readonly ToolStripMenuItem _menuAddOverrideItem;
    private readonly ToolStripMenuItem _menuAutostartItem;
    private readonly ToolStripMenuItem _menuAlwaysAdminItem;
    private readonly ToolStripMenuItem _menuElevateNowItem;
    private readonly ToolStripLabel _menuCategoryAppLabel;
    private readonly ToolStripMenuItem _menuShowHideItem;
    private readonly ToolStripMenuItem _menuRefreshItem;
    private readonly ToolStripMenuItem _menuIntervalItem;
    private readonly ToolStripMenuItem[] _menuIntervalItems;
    private readonly ToolStripMenuItem _menuLanguageItem;
    private readonly ToolStripMenuItem _menuLangPolishItem;
    private readonly ToolStripMenuItem _menuLangEnglishItem;
    private readonly ToolStripMenuItem _menuExitItem;

    private readonly TableLayoutPanel _mainLayout;
    private readonly Label _statusBadgeLabel;
    private readonly Label _adminBadgeLabel;
    private readonly Label _lastUpdatedLabel;
    private readonly Label _intervalLabel;
    private readonly ComboBox _intervalCombo;
    private readonly Button _refreshNowButton;
    private readonly Button _optionsMenuButton;

    private readonly TableLayoutPanel _startupAdminBanner;
    private readonly TableLayoutPanel _startupControlsFlow;
    private readonly Label _adminHintLabel;
    private readonly CheckBox _autostartCheckBox;
    private readonly Button _alwaysAdminButton;
    private readonly Button _restartElevatedButton;

    private readonly TabControl _tabControl;

    // Zakładka 1: Aktywne blokady
    private readonly TabPage _requestsTab;
    private readonly DoubleBufferedListView _requestsListView;
    private readonly Label _requestsEmptyLabel;
    private readonly Button _addOverrideForSelectedButton;
    private readonly Button _pickAppAddOverrideButton;
    private readonly CheckBox _showRawRequestsCheck;
    private readonly TextBox _rawRequestsBox;
    private readonly ToolStripMenuItem _requestsCtxAddOverride;
    private readonly ToolStripMenuItem _requestsCtxCopyName;
    private readonly ToolStripMenuItem _requestsCtxCopyPath;

    // Zakładka 2: Historia wybudzeń
    private readonly TabPage _wakeTab;
    private readonly GroupBox _lastWakeGroup;
    private readonly Button _refreshWakeButton;
    private readonly Label _lastWakeSummaryLabel;
    private readonly DoubleBufferedListView _lastWakeSourcesListView;
    private readonly Label _lastWakeEmptyLabel;
    private readonly CheckBox _showRawLastWakeCheck;
    private readonly TextBox _rawLastWakeBox;
    private readonly GroupBox _wakeEventsGroup;
    private readonly DoubleBufferedListView _wakeEventsListView;
    private readonly Label _wakeEventsEmptyLabel;

    // Zakładka 3: Wyjątki requestsoverride
    private readonly TabPage _overridesTab;
    private readonly DoubleBufferedListView _overridesListView;
    private readonly Label _overridesEmptyLabel;
    private readonly Button _addOverrideButton;
    private readonly Button _editOverrideButton;
    private readonly Button _deleteOverrideButton;
    private readonly Button _refreshOverridesButton;
    private readonly ToolStripMenuItem _overridesCtxEdit;
    private readonly ToolStripMenuItem _overridesCtxDelete;
    private readonly ToolStripMenuItem _overridesCtxCopyName;

    private AppLanguage _language;
    private AppStrings _strings;
    private PowerRequestsSnapshot? _latestRequests;
    private PowerOverridesSnapshot? _latestOverrides;
    private LastWakeSnapshot? _latestLastWake;
    private IReadOnlyList<WakeHistoryEvent>? _latestWakeEvents;
    private string? _latestWakeEventsError;
    private string? _lastRequestsSignature;
    private string? _lastOverridesSignature;
    private string? _lastWakeSignature;
    private string? _lastEventsSignature;
    private string? _lastUpdatedTimeText;

    private StartupConfigurationStatus _startupStatus = new(false, false, false);
    private int _selectedIntervalMs = 3000;
    private int _wakeRefreshVersion;
    private int _liveRefreshVersion;
    private int _pollTickCounter;
    private bool _isRefreshingLive;
    private bool _currentLiveRefreshIncludesOverrides;
    private bool _pendingLiveRefresh;
    private bool _pendingIncludeOverrides;
    private Task? _activeLiveRefreshTask;
    private bool _overrideOperationInProgress;
    private bool _startupOperationInProgress;
    private bool _startupStatusLoaded;
    private string? _lastRawRequestsOutput;
    private string? _lastRawLastWakeOutput;
    private TrayIconState? _lastTrayIconState;
    private string? _lastTrayTooltip;
    private string? _lastStatusBadgeText;
    private Color _lastStatusBadgeBackColor;
    private Color _lastStatusBadgeForeColor;
    private bool _isExiting;
    private bool _initialLoadStarted;
    private bool _suppressNextShow;
    private bool _updatingStartupControls;
    private bool _updatingIntervalControl;
    private bool _inBulkLanguageUpdate;
    private bool _disposed;
    private Rectangle _lastClampedWorkArea;
    private FormWindowState _lastClampedWindowState;
    private int _lastClampedDpi;
    private bool _clampingWindowBounds;
    private bool _bannerWrapUpdatePending;

    internal bool IsShuttingDown => _isExiting || _disposed || IsDisposed || _lifetimeToken.IsCancellationRequested;

    public MainForm(SingleInstanceGuard singleInstanceGuard, bool startMinimized)
    {
        _lifetimeToken = _lifetimeCts.Token;
        _singleInstanceGuard = singleInstanceGuard;
        _startMinimized = startMinimized;
        _suppressNextShow = startMinimized;
        _isAdmin = PrivilegeHelper.IsAdministrator();
        _palette = ThemeHelper.GetCurrentPalette();
        _language = _languageService.LoadLanguage();
        _strings = AppStrings.For(_language);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = _strings.AppTitle;
        MinimumSize = new Size(1100, 600);
        Size = new Size(1120, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Font = TrackResource(new Font("Segoe UI", 9.5f));
        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;
        Icon = _trayIcons.GetIcon(_isAdmin ? TrayIconState.Clear : TrayIconState.NeedsElevation);

        // Wspólne menu kontekstowe z podziałem na dwie kategorie (tray + okno)
        _appContextMenu = TrackResource(new ContextMenuStrip());
        var categoryFont = TrackResource(new Font(_appContextMenu.Font, FontStyle.Bold));

        _menuCategorySystemLabel = new ToolStripLabel(EscapeMnemonic(_strings.MenuCategorySystem))
        {
            Font = categoryFont,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(4, 3, 4, 2)
        };
        _menuAddOverrideItem = new ToolStripMenuItem(_strings.MenuAddOverride, null, async (_, _) => await OpenOverrideDialogAsync());
        _menuAutostartItem = new ToolStripMenuItem(_strings.MenuAutostart, null, async (_, _) => await ToggleAutostartAsync());
        _menuAlwaysAdminItem = new ToolStripMenuItem(_strings.MenuAlwaysAdmin, null, async (_, _) => await ToggleAlwaysRunAsAdminAsync());
        _menuElevateNowItem = new ToolStripMenuItem(_strings.MenuElevateNow, null, (_, _) => OnRestartElevatedClick())
        {
            Visible = !_isAdmin
        };

        _menuCategoryAppLabel = new ToolStripLabel(EscapeMnemonic(_strings.MenuCategoryApp))
        {
            Font = categoryFont,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(4, 3, 4, 2)
        };
        _menuShowHideItem = new ToolStripMenuItem(_strings.MenuShowWindow, null, (_, _) => ToggleVisibilityFromTray())
        {
            Font = categoryFont
        };
        _menuRefreshItem = new ToolStripMenuItem(_strings.MenuRefreshNow, null, async (_, _) => await RefreshAllAsync(forceWakeHistory: true));

        _menuIntervalItem = new ToolStripMenuItem(_strings.MenuRefreshInterval);
        _menuIntervalItems = new ToolStripMenuItem[PollIntervalValuesMs.Length];
        for (int i = 0; i < PollIntervalValuesMs.Length; i++)
        {
            int intervalMs = PollIntervalValuesMs[i];
            var item = new ToolStripMenuItem(FormatIntervalLabel(intervalMs), null, (_, _) => SelectRefreshInterval(intervalMs))
            {
                Checked = intervalMs == _selectedIntervalMs
            };
            _menuIntervalItems[i] = item;
            _menuIntervalItem.DropDownItems.Add(item);
        }

        _menuLanguageItem = new ToolStripMenuItem(_strings.MenuLanguage);
        _menuLangPolishItem = new ToolStripMenuItem(_strings.MenuLanguagePolish, null, (_, _) => SetLanguage(AppLanguage.Polish))
        {
            Checked = _language == AppLanguage.Polish
        };
        _menuLangEnglishItem = new ToolStripMenuItem(_strings.MenuLanguageEnglish, null, (_, _) => SetLanguage(AppLanguage.English))
        {
            Checked = _language == AppLanguage.English
        };
        _menuLanguageItem.DropDownItems.AddRange([_menuLangPolishItem, _menuLangEnglishItem]);

        _menuExitItem = new ToolStripMenuItem(_strings.MenuExit, null, (_, _) => ExitApplication());

        _appContextMenu.Items.AddRange(
        [
            _menuCategorySystemLabel,
            _menuAddOverrideItem,
            _menuAutostartItem,
            _menuAlwaysAdminItem,
            _menuElevateNowItem,
            new ToolStripSeparator(),
            _menuCategoryAppLabel,
            _menuShowHideItem,
            _menuRefreshItem,
            _menuIntervalItem,
            _menuLanguageItem,
            _menuExitItem
        ]);
        _appContextMenu.Opening += (_, _) =>
        {
            _menuShowHideItem.Text = Visible && WindowState != FormWindowState.Minimized
                ? _strings.MenuHideToTray
                : _strings.MenuShowWindow;
        };

        _notifyIcon = new NotifyIcon
        {
            Icon = _trayIcons.GetIcon(_isAdmin ? TrayIconState.Clear : TrayIconState.NeedsElevation),
            Text = ClampTooltip(_strings.TrayTooltipStarting),
            ContextMenuStrip = _appContextMenu,
            Visible = true
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowFromTray();
            }
        };

        // Główny układ okna
        _mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12)
        };
        _mainLayout.SuspendLayout();
        _mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        _mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        Controls.Add(_mainLayout);

        // 1. Pasek nagłówka
        var headerPanel = BuildHeaderPanel(
            out _adminBadgeLabel,
            out _statusBadgeLabel,
            out _lastUpdatedLabel,
            out _intervalLabel,
            out _intervalCombo,
            out _refreshNowButton,
            out _optionsMenuButton);
        headerPanel.ContextMenuStrip = _appContextMenu;
        _mainLayout.Controls.Add(headerPanel, 0, 0);

        // 2. Pasek wskazówki stałego trybu administratora i autostartu
        _startupAdminBanner = BuildStartupAdminBanner(
            out _startupControlsFlow,
            out _adminHintLabel,
            out _autostartCheckBox,
            out _alwaysAdminButton,
            out _restartElevatedButton);
        _startupAdminBanner.ContextMenuStrip = _appContextMenu;
        _mainLayout.Controls.Add(_startupAdminBanner, 0, 1);

        // 3. Zakładki
        _tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0)
        };
        _mainLayout.Controls.Add(_tabControl, 0, 2);

        _requestsTab = BuildRequestsTab(
            out _requestsListView,
            out _requestsEmptyLabel,
            out _addOverrideForSelectedButton,
            out _pickAppAddOverrideButton,
            out _showRawRequestsCheck,
            out _rawRequestsBox,
            out _requestsCtxAddOverride,
            out _requestsCtxCopyName,
            out _requestsCtxCopyPath);

        _wakeTab = BuildWakeHistoryTab(
            out _lastWakeGroup,
            out _refreshWakeButton,
            out _lastWakeSummaryLabel,
            out _lastWakeSourcesListView,
            out _lastWakeEmptyLabel,
            out _showRawLastWakeCheck,
            out _rawLastWakeBox,
            out _wakeEventsGroup,
            out _wakeEventsListView,
            out _wakeEventsEmptyLabel);

        _overridesTab = BuildOverridesTab(
            out _overridesListView,
            out _overridesEmptyLabel,
            out _addOverrideButton,
            out _editOverrideButton,
            out _deleteOverrideButton,
            out _refreshOverridesButton,
            out _overridesCtxEdit,
            out _overridesCtxDelete,
            out _overridesCtxCopyName);

        _tabControl.TabPages.AddRange([_requestsTab, _wakeTab, _overridesTab]);
        _tabControl.SelectedIndexChanged += async (_, _) =>
        {
            if (_initialLoadStarted && !IsDisposed && !_isExiting && _tabControl.SelectedTab == _overridesTab)
            {
                await RefreshLiveStateAsync(includeOverrides: true);
            }
        };

        _lastTrayIconState = _isAdmin ? TrayIconState.Clear : TrayIconState.NeedsElevation;
        _lastTrayTooltip = _notifyIcon.Text;
        _lastStatusBadgeText = _statusBadgeLabel.Text;
        _lastStatusBadgeBackColor = _statusBadgeLabel.BackColor;
        _lastStatusBadgeForeColor = _statusBadgeLabel.ForeColor;
        UpdateLastUpdatedLabelMinWidth();
        SetStartupControlsEnabled(false, includeRestartButton: false);

        _mainLayout.ResumeLayout(performLayout: true);
        ResumeLayout(performLayout: true);
        ClampWindowBoundsToWorkingArea();

        _pollTimer = new System.Windows.Forms.Timer { Interval = _selectedIntervalMs };
        _pollTimer.Tick += async (_, _) =>
        {
            int tick = ++_pollTickCounter;
            bool includeOverrides = (tick % 10) == 0;
            await RefreshLiveStateAsync(includeOverrides: includeOverrides, queueIfBusy: includeOverrides);
        };

        SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
        _singleInstanceGuard.StartActivationListener(() =>
        {
            if (!IsDisposed && IsHandleCreated && !_isExiting)
            {
                try
                {
                    BeginInvoke(ShowFromTray);
                }
                catch (ObjectDisposedException) when (IsShuttingDown)
                {
                }
                catch (InvalidOperationException) when (IsShuttingDown)
                {
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError(ex.ToString());
                }
            }
        });
    }

    public void SetLanguage(AppLanguage language, bool persist = true)
    {
        if (_language == language)
        {
            return;
        }

        _language = language;
        _strings = AppStrings.For(language);
        if (persist)
        {
            _languageService.SaveLanguage(language);
        }

        ApplyLanguage();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_suppressNextShow && value)
        {
            _suppressNextShow = false;
            if (!IsHandleCreated)
            {
                CreateHandle();
            }

            StartInitialLoadIfNeeded();
            base.SetVisibleCore(false);
            UpdatePollingTimerState();
            return;
        }

        base.SetVisibleCore(value);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeHelper.ApplyTitleBarTheme(this, _palette.IsDark);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        StartInitialLoadIfNeeded();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ClampWindowBoundsToWorkingArea();
        UpdateBannerHintWrapWidth();
        UpdateAllEmptyLabelWrapWidths();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ClampWindowBoundsToWorkingArea(e.SuggestedRectangle);
        UpdateLastUpdatedLabelMinWidth();
        UpdateBannerHintWrapWidth();
        UpdateAllEmptyLabelWrapWidths();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        RefreshWindowBoundsIfScreenChanged();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        if (_clampingWindowBounds
            || !IsHandleCreated
            || !Visible
            || WindowState == FormWindowState.Minimized
            || IsDisposed
            || _isExiting)
        {
            return;
        }

        Rectangle workArea = (Screen.FromControl(this) ?? Screen.PrimaryScreen)?.WorkingArea ?? Rectangle.Empty;
        if (workArea.IsEmpty)
        {
            return;
        }

        if (workArea != _lastClampedWorkArea
            || WindowState != _lastClampedWindowState
            || DeviceDpi != _lastClampedDpi
            || (WindowState == FormWindowState.Normal
                && (Size.Width > workArea.Width || Size.Height > workArea.Height)))
        {
            ClampWindowBoundsToWorkingArea();
            UpdateBannerHintWrapWidth();
            UpdateAllEmptyLabelWrapWidths();
        }
        else if (WindowState == FormWindowState.Normal)
        {
            EnsureLocationWithinWorkingArea(workArea);
        }
    }

    private void RefreshWindowBoundsIfScreenChanged()
    {
        if (_clampingWindowBounds
            || !IsHandleCreated
            || !Visible
            || WindowState == FormWindowState.Minimized
            || IsDisposed
            || _isExiting)
        {
            return;
        }

        Rectangle workArea = (Screen.FromControl(this) ?? Screen.PrimaryScreen)?.WorkingArea ?? Rectangle.Empty;
        if (workArea == _lastClampedWorkArea
            && WindowState == _lastClampedWindowState
            && DeviceDpi == _lastClampedDpi)
        {
            return;
        }

        ClampWindowBoundsToWorkingArea();
        UpdateBannerHintWrapWidth();
        UpdateAllEmptyLabelWrapWidths();
    }

    internal static (Size MinimumSize, Size ClampedSize) ComputeClampedWindowSizes(
        Size desiredMinSize,
        Size currentSize,
        Rectangle workArea)
    {
        int maxMinWidth = Math.Max(320, workArea.Width - 24);
        int maxMinHeight = Math.Max(240, workArea.Height - 24);

        Size minSize = new Size(
            Math.Min(desiredMinSize.Width, maxMinWidth),
            Math.Min(desiredMinSize.Height, maxMinHeight));

        int clampedWidth = Math.Clamp(currentSize.Width, minSize.Width, Math.Max(minSize.Width, workArea.Width));
        int clampedHeight = Math.Clamp(currentSize.Height, minSize.Height, Math.Max(minSize.Height, workArea.Height));

        return (minSize, new Size(clampedWidth, clampedHeight));
    }

    internal static Point ClampLocationToWorkingArea(
        Point currentLocation,
        Size windowSize,
        Rectangle workArea)
    {
        int maxX = Math.Max(workArea.Left, workArea.Right - windowSize.Width);
        int maxY = Math.Max(workArea.Top, workArea.Bottom - windowSize.Height);
        int x = Math.Clamp(currentLocation.X, workArea.Left, maxX);
        int y = Math.Clamp(currentLocation.Y, workArea.Top, maxY);
        return new Point(x, y);
    }

    private void EnsureLocationWithinWorkingArea(Rectangle workArea)
    {
        if (!IsHandleCreated
            || !Visible
            || WindowState != FormWindowState.Normal
            || IsDisposed
            || _isExiting)
        {
            return;
        }

        Point clampedLocation = ClampLocationToWorkingArea(Location, Size, workArea);
        if (Location == clampedLocation)
        {
            return;
        }

        bool previousGuard = _clampingWindowBounds;
        _clampingWindowBounds = true;
        try
        {
            Location = clampedLocation;
        }
        finally
        {
            _clampingWindowBounds = previousGuard;
        }
    }

    private void ClampWindowBoundsToWorkingArea(Rectangle? suggestedBounds = null)
    {
        if (_clampingWindowBounds || IsDisposed || _isExiting)
        {
            return;
        }

        _clampingWindowBounds = true;
        try
        {
            Screen? screen = suggestedBounds is { Width: > 0, Height: > 0 } rect
                ? Screen.FromRectangle(rect)
                : IsHandleCreated
                    ? Screen.FromControl(this)
                    : Screen.FromPoint(Cursor.Position);
            screen ??= Screen.PrimaryScreen;
            Rectangle workArea = screen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
            Size desiredMinSize = new Size(
                LogicalToDeviceUnits(BaseMinWidth),
                LogicalToDeviceUnits(BaseMinHeight));

            var (minSize, clampedSize) = ComputeClampedWindowSizes(desiredMinSize, Size, workArea);
            if (MinimumSize != minSize)
            {
                MinimumSize = minSize;
            }

            if (WindowState == FormWindowState.Normal && Size != clampedSize)
            {
                Size = clampedSize;
            }

            EnsureLocationWithinWorkingArea(workArea);

            _lastClampedWorkArea = workArea;
            _lastClampedWindowState = WindowState;
            _lastClampedDpi = DeviceDpi;
        }
        finally
        {
            _clampingWindowBounds = false;
        }
    }

    private void StartInitialLoadIfNeeded()
    {
        if (!_initialLoadStarted)
        {
            _initialLoadStarted = true;
            _ = InitializeMonitoringAsync();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_initialLoadStarted && WindowState == FormWindowState.Minimized && !_isExiting)
        {
            HideToTray();
            return;
        }

        if (WindowState == FormWindowState.Normal && _lastClampedWindowState != FormWindowState.Normal)
        {
            RefreshWindowBoundsIfScreenChanged();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        bool firstDispose = disposing && !_disposed;
        if (firstDispose)
        {
            _isExiting = true;
            _disposed = true;
            SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
            _pollTimer.Stop();
            _pollTimer.Dispose();
            _lifetimeCts.Cancel();
            _lifetimeCts.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _trayIcons.Dispose();
        }

        base.Dispose(disposing);

        if (firstDispose)
        {
            foreach (var resource in _ownedResources)
            {
                resource.Dispose();
            }

            _ownedResources.Clear();
        }
    }

    private T TrackResource<T>(T resource) where T : IDisposable
    {
        _ownedResources.Add(resource);
        return resource;
    }

    private async Task InitializeMonitoringAsync()
    {
        try
        {
            await RefreshStartupStatusAsync();
            await RefreshAllAsync(forceWakeHistory: true);
            if (!IsDisposed)
            {
                UpdatePollingTimerState();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
    }

    private void OnSystemPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume || IsDisposed || !IsHandleCreated || _isExiting)
        {
            return;
        }

        try
        {
            BeginInvoke(async () =>
            {
                try
                {
                    await Task.Delay(1500, _lifetimeToken);
                    if (!IsDisposed && !_isExiting)
                    {
                        await RefreshAllAsync(forceWakeHistory: true);
                    }
                }
                catch (OperationCanceledException) when (IsShuttingDown)
                {
                }
                catch (ObjectDisposedException) when (IsShuttingDown)
                {
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError(ex.ToString());
                }
            });
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (InvalidOperationException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
    }

    private Panel BuildHeaderPanel(
        out Label adminBadge,
        out Label statusBadge,
        out Label lastUpdated,
        out Label intervalLabel,
        out ComboBox intervalCombo,
        out Button refreshButton,
        out Button optionsButton)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _palette.SurfaceBg,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(grid);

        var titleLabel = new Label
        {
            Text = _strings.AppTitle,
            Font = TrackResource(new Font("Segoe UI Semibold", 13f)),
            AutoSize = true,
            ForeColor = _palette.TextPrimary,
            Margin = new Padding(0, 0, 10, 0)
        };

        adminBadge = new Label
        {
            Text = _isAdmin ? _strings.AdminBadge : _strings.NonAdminBadge,
            AutoSize = true,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = _isAdmin ? _palette.SuccessBg : _palette.CardBg,
            ForeColor = _isAdmin ? _palette.SuccessFg : _palette.TextSecondary
        };

        statusBadge = new Label
        {
            Text = _strings.CheckingStatus,
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
            Margin = new Padding(0),
            BackColor = _palette.CardBg,
            ForeColor = _palette.TextPrimary,
            Font = TrackResource(new Font("Segoe UI Semibold", 9f))
        };

        var leftFlow = CreateAlignedRow(titleLabel, adminBadge, statusBadge);
        grid.Controls.Add(leftFlow, 0, 0);

        lastUpdated = new Label
        {
            Text = _strings.UpdatedLabel("--:--:--"),
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(0, 0, 8, 0)
        };

        intervalLabel = new Label
        {
            Text = _strings.RefreshIntervalPrefix,
            AutoSize = true,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(0, 0, 4, 0)
        };

        intervalCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 78,
            BackColor = _palette.InputBg,
            ForeColor = _palette.TextPrimary,
            Margin = new Padding(0, 0, 8, 0)
        };
        PopulateIntervalCombo(intervalCombo, _selectedIntervalMs);
        var localCombo = intervalCombo;
        intervalCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingIntervalControl)
            {
                return;
            }

            if (localCombo.SelectedItem is PollIntervalOption option)
            {
                SelectRefreshInterval(option.IntervalMs);
            }
        };

        refreshButton = new Button
        {
            Text = _strings.RefreshButton,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(0)
        };
        refreshButton.Click += async (_, _) => await RefreshAllAsync(forceWakeHistory: true);

        optionsButton = new Button
        {
            Text = _strings.OptionsButton,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(6, 0, 0, 0)
        };
        var localOptionsBtn = optionsButton;
        optionsButton.Click += (_, _) => _appContextMenu.Show(localOptionsBtn, new Point(0, localOptionsBtn.Height));

        var rightFlow = CreateAlignedRow(lastUpdated, intervalLabel, intervalCombo, refreshButton, optionsButton);
        rightFlow.Anchor = AnchorStyles.Right;
        rightFlow.Margin = new Padding(8, 0, 0, 0);
        grid.Controls.Add(rightFlow, 1, 0);

        return panel;
    }

    private TableLayoutPanel BuildStartupAdminBanner(
        out TableLayoutPanel controlsFlow,
        out Label hintLabel,
        out CheckBox autostartCheckBox,
        out Button alwaysAdminButton,
        out Button restartElevatedButton)
    {
        var banner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _isAdmin ? _palette.CardBg : _palette.WarningBg,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 6, 0, 0),
            ColumnCount = 2,
            RowCount = 1
        };
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        banner.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        hintLabel = new Label
        {
            Text = _isAdmin ? _strings.HintAdminAlwaysOff : _strings.HintNonAdmin,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _isAdmin ? _palette.TextSecondary : _palette.WarningFg,
            Margin = new Padding(0, 0, 12, 0)
        };

        autostartCheckBox = new CheckBox
        {
            Text = _strings.AutostartCheckbox,
            AutoSize = true,
            ForeColor = _palette.TextPrimary,
            Margin = new Padding(0, 0, 12, 0)
        };
        var localAutostartCheck = autostartCheckBox;
        localAutostartCheck.CheckedChanged += async (_, _) =>
        {
            if (_updatingStartupControls)
            {
                return;
            }

            await ToggleAutostartAsync(localAutostartCheck.Checked);
        };

        alwaysAdminButton = new Button
        {
            Text = _strings.AlwaysAdminEnableButton,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(0, 0, _isAdmin ? 0 : 6, 0)
        };
        alwaysAdminButton.Click += async (_, _) => await ToggleAlwaysRunAsAdminAsync();

        restartElevatedButton = new Button
        {
            Text = _strings.RestartAdminNowButton,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 2, 8, 2),
            Visible = !_isAdmin,
            Margin = new Padding(0)
        };
        restartElevatedButton.Click += (_, _) => OnRestartElevatedClick();

        controlsFlow = CreateAlignedRow(autostartCheckBox, alwaysAdminButton, restartElevatedButton);
        controlsFlow.Anchor = AnchorStyles.Right;
        controlsFlow.Margin = new Padding(0);

        banner.Controls.Add(hintLabel, 0, 0);
        banner.Controls.Add(controlsFlow, 1, 0);

        banner.SizeChanged += (_, _) => ScheduleBannerHintWrapWidthUpdate();
        controlsFlow.SizeChanged += (_, _) => ScheduleBannerHintWrapWidthUpdate();

        return banner;
    }

    private TabPage BuildRequestsTab(
        out DoubleBufferedListView listView,
        out Label emptyLabel,
        out Button addForSelectedBtn,
        out Button pickAppBtn,
        out CheckBox showRawCheck,
        out TextBox rawBox,
        out ToolStripMenuItem ctxAddOverride,
        out ToolStripMenuItem ctxCopyName,
        out ToolStripMenuItem ctxCopyPath)
    {
        var tab = new TabPage(_strings.TabRequests)
        {
            BackColor = _palette.WindowBg,
            Padding = new Padding(8)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tab.Controls.Add(layout);

        addForSelectedBtn = new Button
        {
            Text = _strings.BtnAddOverrideSelected,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Enabled = false,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 8, 0)
        };
        addForSelectedBtn.Click += async (_, _) => await OpenOverrideDialogForSelectedRequestAsync();

        pickAppBtn = new Button
        {
            Text = EscapeMnemonic(_strings.BtnPickAppAddOverride),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 12, 0)
        };
        pickAppBtn.Click += async (_, _) => await OpenOverrideDialogAsync();

        showRawCheck = new CheckBox
        {
            Text = _strings.ChkShowRawRequests,
            AutoSize = true,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(0)
        };

        var toolbar = CreateAlignedRow(addForSelectedBtn, pickAppBtn, showRawCheck);
        toolbar.Margin = new Padding(0, 0, 0, 6);
        layout.Controls.Add(toolbar, 0, 0);

        var listHost = new Panel
        {
            Dock = DockStyle.Fill
        };
        layout.Controls.Add(listHost, 0, 1);

        listView = new DoubleBufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            GridLines = true,
            BackColor = _palette.SurfaceBg,
            ForeColor = _palette.TextPrimary
        };
        listView.Columns.Add(_strings.ColCategory, 110);
        listView.Columns.Add(_strings.ColType, 90);
        listView.Columns.Add(_strings.ColObjectApp, 260);
        listView.Columns.Add(_strings.ColReasonDetails, 300);
        listView.Columns.Add(_strings.ColOverride, 130);

        var localRequestsList = listView;
        localRequestsList.SelectedIndexChanged += (_, _) => UpdateOverrideActionControlsEnabled();
        localRequestsList.DoubleClick += async (_, _) => await OpenOverrideDialogForSelectedRequestAsync();

        var ctxMenu = TrackResource(new ContextMenuStrip());
        ctxAddOverride = new ToolStripMenuItem(_strings.CtxAddOverride, null, async (_, _) => await OpenOverrideDialogForSelectedRequestAsync());
        ctxCopyName = new ToolStripMenuItem(_strings.CtxCopyName, null, (_, _) => CopySelectedRequestField(useRawCaller: false));
        ctxCopyPath = new ToolStripMenuItem(_strings.CtxCopyPath, null, (_, _) => CopySelectedRequestField(useRawCaller: true));
        ctxMenu.Items.AddRange([ctxAddOverride, new ToolStripSeparator(), ctxCopyName, ctxCopyPath]);
        ctxMenu.Opening += (_, e) =>
        {
            if (localRequestsList.SelectedItems.Count == 0)
            {
                e.Cancel = true;
            }
        };
        listView.ContextMenuStrip = ctxMenu;

        emptyLabel = CreateEmptyStateLabel(_strings.RequestsLoading, listHost, minHeight: 32);

        listHost.Controls.Add(listView);
        listHost.Controls.Add(emptyLabel);

        rawBox = CreateRawOutputBox();
        var localRawBox = rawBox;
        var localShowRaw = showRawCheck;
        localShowRaw.CheckedChanged += (_, _) => localRawBox.Visible = localShowRaw.Checked;
        layout.Controls.Add(rawBox, 0, 2);

        return tab;
    }

    private TabPage BuildWakeHistoryTab(
        out GroupBox lastWakeGroup,
        out Button refreshWakeBtn,
        out Label lastWakeSummary,
        out DoubleBufferedListView lastWakeListView,
        out Label lastWakeEmptyLabel,
        out CheckBox showRawLastWakeCheck,
        out TextBox rawLastWakeBox,
        out GroupBox eventsGroup,
        out DoubleBufferedListView eventsListView,
        out Label eventsEmptyLabel)
    {
        var tab = new TabPage(_strings.TabWakeHistory)
        {
            BackColor = _palette.WindowBg,
            Padding = new Padding(8)
        };

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
        tab.Controls.Add(split);

        // Górna sekcja: powercfg /lastwake
        lastWakeGroup = new GroupBox
        {
            Text = _strings.GrpLastWake,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            ForeColor = _palette.TextPrimary
        };
        split.Controls.Add(lastWakeGroup, 0, 0);

        var topLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        topLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        lastWakeGroup.Controls.Add(topLayout);

        refreshWakeBtn = new Button
        {
            Text = _strings.BtnRefreshHistory,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 12, 0)
        };
        refreshWakeBtn.Click += async (_, _) => await RefreshWakeHistoryAsync();

        showRawLastWakeCheck = new CheckBox
        {
            Text = _strings.ChkShowRawLastWake,
            AutoSize = true,
            ForeColor = _palette.TextSecondary,
            Margin = new Padding(0, 0, 14, 0)
        };

        lastWakeSummary = new Label
        {
            Text = _strings.LastWakeSummaryPlaceholder,
            AutoSize = true,
            ForeColor = _palette.TextPrimary,
            Margin = new Padding(0)
        };

        var topBar = CreateAlignedRow(refreshWakeBtn, showRawLastWakeCheck, lastWakeSummary);
        topBar.Margin = new Padding(0, 0, 0, 6);
        topLayout.Controls.Add(topBar, 0, 0);

        var topContentHost = new Panel { Dock = DockStyle.Fill };
        topLayout.Controls.Add(topContentHost, 0, 1);

        var topListHost = new Panel { Dock = DockStyle.Fill };
        topContentHost.Controls.Add(topListHost);

        lastWakeListView = new DoubleBufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            BackColor = _palette.SurfaceBg,
            ForeColor = _palette.TextPrimary
        };
        lastWakeListView.Columns.Add(_strings.ColWakeSource, 220);
        lastWakeListView.Columns.Add(_strings.ColType, 110);
        lastWakeListView.Columns.Add(_strings.ColDescription, 220);
        lastWakeListView.Columns.Add(_strings.ColManufacturer, 150);
        lastWakeListView.Columns.Add(_strings.ColInstancePath, 220);

        lastWakeEmptyLabel = CreateEmptyStateLabel(string.Empty, topListHost, minHeight: 28);

        topListHost.Controls.Add(lastWakeListView);
        topListHost.Controls.Add(lastWakeEmptyLabel);

        rawLastWakeBox = CreateRawOutputBox();
        rawLastWakeBox.Dock = DockStyle.Fill;
        rawLastWakeBox.Margin = new Padding(0);
        topContentHost.Controls.Add(rawLastWakeBox);

        var localTopListHost = topListHost;
        var localRawLastWake = rawLastWakeBox;
        var localShowRawLastWake = showRawLastWakeCheck;
        localShowRawLastWake.CheckedChanged += (_, _) =>
        {
            bool showRaw = localShowRawLastWake.Checked;
            localRawLastWake.Visible = showRaw;
            localTopListHost.Visible = !showRaw;
        };

        // Dolna sekcja: Dziennik Zdarzeń Windows
        eventsGroup = new GroupBox
        {
            Text = _strings.GrpWakeEvents,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            Margin = new Padding(0, 8, 0, 0),
            ForeColor = _palette.TextPrimary
        };
        split.Controls.Add(eventsGroup, 0, 1);

        var eventsHost = new Panel { Dock = DockStyle.Fill };
        eventsGroup.Controls.Add(eventsHost);

        eventsListView = new DoubleBufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            BackColor = _palette.SurfaceBg,
            ForeColor = _palette.TextPrimary
        };
        eventsListView.Columns.Add(_strings.ColWakeTime, 145);
        eventsListView.Columns.Add(_strings.ColSleepTime, 145);
        eventsListView.Columns.Add(_strings.ColSourceReason, 250);
        eventsListView.Columns.Add(_strings.ColEventLog, 140);
        eventsListView.Columns.Add(_strings.ColDetails, 240);

        eventsEmptyLabel = CreateEmptyStateLabel(string.Empty, eventsHost, minHeight: 28);

        eventsHost.Controls.Add(eventsListView);
        eventsHost.Controls.Add(eventsEmptyLabel);

        return tab;
    }

    private TabPage BuildOverridesTab(
        out DoubleBufferedListView listView,
        out Label emptyLabel,
        out Button addBtn,
        out Button editBtn,
        out Button deleteBtn,
        out Button refreshBtn,
        out ToolStripMenuItem ctxEdit,
        out ToolStripMenuItem ctxDelete,
        out ToolStripMenuItem ctxCopyName)
    {
        var tab = new TabPage(_strings.TabOverrides)
        {
            BackColor = _palette.WindowBg,
            Padding = new Padding(8)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        tab.Controls.Add(layout);

        addBtn = new Button
        {
            Text = _strings.BtnAddOverride,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 8, 0)
        };
        addBtn.Click += async (_, _) => await OpenOverrideDialogAsync();

        editBtn = new Button
        {
            Text = _strings.BtnEditOverride,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Enabled = false,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 8, 0)
        };
        editBtn.Click += async (_, _) => await EditSelectedOverrideAsync();

        deleteBtn = new Button
        {
            Text = _strings.BtnDeleteOverride,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Enabled = false,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 8, 0)
        };
        deleteBtn.Click += async (_, _) => await DeleteSelectedOverrideAsync();

        refreshBtn = new Button
        {
            Text = _strings.RefreshButton,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0)
        };
        refreshBtn.Click += async (_, _) => await RefreshLiveStateAsync(includeOverrides: true);

        var toolbar = CreateAlignedRow(addBtn, editBtn, deleteBtn, refreshBtn);
        toolbar.Margin = new Padding(0, 0, 0, 6);
        layout.Controls.Add(toolbar, 0, 0);

        var listHost = new Panel { Dock = DockStyle.Fill };
        layout.Controls.Add(listHost, 0, 1);

        listView = new DoubleBufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            GridLines = true,
            BackColor = _palette.SurfaceBg,
            ForeColor = _palette.TextPrimary
        };
        listView.Columns.Add(_strings.ColType, 110);
        listView.Columns.Add(_strings.ColName, 460);
        listView.Columns.Add(_strings.ColIgnoredRequests, 260);

        var localList = listView;
        localList.SelectedIndexChanged += (_, _) => UpdateOverrideActionControlsEnabled();
        localList.DoubleClick += async (_, _) => await EditSelectedOverrideAsync();

        var ctxMenu = TrackResource(new ContextMenuStrip());
        ctxEdit = new ToolStripMenuItem(_strings.CtxEditOverride, null, async (_, _) => await EditSelectedOverrideAsync());
        ctxDelete = new ToolStripMenuItem(_strings.CtxDeleteOverride, null, async (_, _) => await DeleteSelectedOverrideAsync());
        ctxCopyName = new ToolStripMenuItem(_strings.CtxCopyOverrideName, null, (_, _) => CopySelectedOverrideName());
        ctxMenu.Items.AddRange([ctxEdit, ctxDelete, new ToolStripSeparator(), ctxCopyName]);
        ctxMenu.Opening += (_, e) =>
        {
            if (localList.SelectedItems.Count == 0)
            {
                e.Cancel = true;
            }
        };
        listView.ContextMenuStrip = ctxMenu;

        emptyLabel = CreateEmptyStateLabel(_strings.NoOverridesEmpty, listHost, minHeight: 32);

        listHost.Controls.Add(listView);
        listHost.Controls.Add(emptyLabel);

        return tab;
    }

    private Label CreateEmptyStateLabel(string initialText, Control hostPanel, int minHeight)
    {
        var label = new Label
        {
            Text = initialText,
            Dock = DockStyle.Bottom,
            AutoSize = true,
            MinimumSize = new Size(0, minHeight),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 6, 8, 6),
            BackColor = _palette.CardBg,
            ForeColor = _palette.TextSecondary,
            Visible = false
        };
        _emptyStateLabels.Add((label, hostPanel));
        hostPanel.SizeChanged += (_, _) => UpdateEmptyLabelWrapWidth(label, hostPanel);
        label.VisibleChanged += (_, _) =>
        {
            if (label.Visible)
            {
                UpdateEmptyLabelWrapWidth(label, hostPanel);
            }
        };
        label.TextChanged += (_, _) =>
        {
            if (label.Visible)
            {
                hostPanel.PerformLayout();
            }
        };
        return label;
    }

    private static void UpdateEmptyLabelWrapWidth(Label label, Control hostPanel)
    {
        int width = hostPanel.ClientSize.Width;
        if (width <= 16)
        {
            return;
        }

        int minHeight = label.MinimumSize.Height;
        if (label.MaximumSize.Width != width || label.MinimumSize.Width != width)
        {
            if (width < label.MinimumSize.Width)
            {
                label.MinimumSize = new Size(width, minHeight);
                label.MaximumSize = new Size(width, 0);
            }
            else
            {
                label.MaximumSize = new Size(width, 0);
                label.MinimumSize = new Size(width, minHeight);
            }

            if (label.Visible)
            {
                hostPanel.PerformLayout();
            }
        }
    }

    private void UpdateAllEmptyLabelWrapWidths()
    {
        foreach (var (label, host) in _emptyStateLabels)
        {
            UpdateEmptyLabelWrapWidth(label, host);
        }
    }

    private TextBox CreateRawOutputBox() => new()
    {
        Dock = DockStyle.Top,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Height = 130,
        Visible = false,
        Font = TrackResource(new Font("Consolas", 9f)),
        BackColor = _palette.InputBg,
        ForeColor = _palette.TextPrimary,
        Margin = new Padding(0, 8, 0, 0)
    };

    private void ApplyLanguage()
    {
        _inBulkLanguageUpdate = true;
        SuspendLayoutRecursive(this);
        try
        {
            Text = _strings.AppTitle;
            _adminBadgeLabel.Text = _isAdmin ? _strings.AdminBadge : _strings.NonAdminBadge;
            UpdateLastUpdatedLabelMinWidth();
            _lastUpdatedLabel.Text = _strings.UpdatedLabel(_lastUpdatedTimeText ?? "--:--:--");
            _intervalLabel.Text = _strings.RefreshIntervalPrefix;
            _refreshNowButton.Text = _strings.RefreshButton;
            _optionsMenuButton.Text = _strings.OptionsButton;

            _updatingIntervalControl = true;
            try
            {
                PopulateIntervalCombo(_intervalCombo, _selectedIntervalMs);
            }
            finally
            {
                _updatingIntervalControl = false;
            }

            // Wspólne menu kontekstowe
            _menuCategorySystemLabel.Text = EscapeMnemonic(_strings.MenuCategorySystem);
            _menuAddOverrideItem.Text = _strings.MenuAddOverride;
            _menuAutostartItem.Text = _strings.MenuAutostart;
            _menuAlwaysAdminItem.Text = _strings.MenuAlwaysAdmin;
            _menuElevateNowItem.Text = _strings.MenuElevateNow;
            _menuCategoryAppLabel.Text = EscapeMnemonic(_strings.MenuCategoryApp);
            _menuShowHideItem.Text = Visible && WindowState != FormWindowState.Minimized
                ? _strings.MenuHideToTray
                : _strings.MenuShowWindow;
            _menuRefreshItem.Text = _strings.MenuRefreshNow;
            _menuIntervalItem.Text = _strings.MenuRefreshInterval;
            for (int i = 0; i < PollIntervalValuesMs.Length; i++)
            {
                _menuIntervalItems[i].Text = FormatIntervalLabel(PollIntervalValuesMs[i]);
            }

            _menuLanguageItem.Text = _strings.MenuLanguage;
            _menuLangPolishItem.Text = _strings.MenuLanguagePolish;
            _menuLangEnglishItem.Text = _strings.MenuLanguageEnglish;
            _menuLangPolishItem.Checked = _language == AppLanguage.Polish;
            _menuLangEnglishItem.Checked = _language == AppLanguage.English;
            _menuExitItem.Text = _strings.MenuExit;

            // Pasek wskazówki i autostartu
            _autostartCheckBox.Text = _strings.AutostartCheckbox;
            _restartElevatedButton.Text = _strings.RestartAdminNowButton;

            // Zakładka 1: Aktywne blokady
            _requestsTab.Text = _strings.TabRequests;
            _addOverrideForSelectedButton.Text = _strings.BtnAddOverrideSelected;
            _pickAppAddOverrideButton.Text = EscapeMnemonic(_strings.BtnPickAppAddOverride);
            _showRawRequestsCheck.Text = _strings.ChkShowRawRequests;
            _requestsListView.Columns[0].Text = _strings.ColCategory;
            _requestsListView.Columns[1].Text = _strings.ColType;
            _requestsListView.Columns[2].Text = _strings.ColObjectApp;
            _requestsListView.Columns[3].Text = _strings.ColReasonDetails;
            _requestsListView.Columns[4].Text = _strings.ColOverride;
            _requestsCtxAddOverride.Text = _strings.CtxAddOverride;
            _requestsCtxCopyName.Text = _strings.CtxCopyName;
            _requestsCtxCopyPath.Text = _strings.CtxCopyPath;

            // Zakładka 2: Historia wybudzeń
            _wakeTab.Text = _strings.TabWakeHistory;
            _lastWakeGroup.Text = _strings.GrpLastWake;
            _refreshWakeButton.Text = _strings.BtnRefreshHistory;
            _showRawLastWakeCheck.Text = _strings.ChkShowRawLastWake;
            _lastWakeSourcesListView.Columns[0].Text = _strings.ColWakeSource;
            _lastWakeSourcesListView.Columns[1].Text = _strings.ColType;
            _lastWakeSourcesListView.Columns[2].Text = _strings.ColDescription;
            _lastWakeSourcesListView.Columns[3].Text = _strings.ColManufacturer;
            _lastWakeSourcesListView.Columns[4].Text = _strings.ColInstancePath;
            _wakeEventsGroup.Text = _strings.GrpWakeEvents;
            _wakeEventsListView.Columns[0].Text = _strings.ColWakeTime;
            _wakeEventsListView.Columns[1].Text = _strings.ColSleepTime;
            _wakeEventsListView.Columns[2].Text = _strings.ColSourceReason;
            _wakeEventsListView.Columns[3].Text = _strings.ColEventLog;
            _wakeEventsListView.Columns[4].Text = _strings.ColDetails;

            // Zakładka 3: Wyjątki
            _overridesTab.Text = _strings.TabOverrides;
            _addOverrideButton.Text = _strings.BtnAddOverride;
            _editOverrideButton.Text = _strings.BtnEditOverride;
            _deleteOverrideButton.Text = _strings.BtnDeleteOverride;
            _refreshOverridesButton.Text = _strings.RefreshButton;
            _overridesListView.Columns[0].Text = _strings.ColType;
            _overridesListView.Columns[1].Text = _strings.ColName;
            _overridesListView.Columns[2].Text = _strings.ColIgnoredRequests;
            _overridesCtxEdit.Text = _strings.CtxEditOverride;
            _overridesCtxDelete.Text = _strings.CtxDeleteOverride;
            _overridesCtxCopyName.Text = _strings.CtxCopyOverrideName;

            // Wymuszenie odświeżenia widoków w nowym języku
            _lastRequestsSignature = null;
            _lastOverridesSignature = null;
            _lastWakeSignature = null;
            _lastEventsSignature = null;
            ++_liveRefreshVersion;

            RenderStartupStatus();

            if (_latestRequests is null)
            {
                _statusBadgeLabel.Text = _strings.CheckingStatus;
                _lastStatusBadgeText = _strings.CheckingStatus;
                _lastTrayTooltip = ClampTooltip(_strings.TrayTooltipStarting);
                _notifyIcon.Text = _lastTrayTooltip;
                _requestsEmptyLabel.Text = _strings.RequestsLoading;
            }
            else
            {
                RenderLiveState();
            }

            if (_latestLastWake is not null && _latestWakeEvents is not null)
            {
                RenderWakeHistory(_latestLastWake, _latestWakeEvents, _latestWakeEventsError);
            }
            else
            {
                _lastWakeSummaryLabel.Text = _strings.LastWakeSummaryPlaceholder;
            }

            if (_initialLoadStarted)
            {
                bool needsLiveErrorRefresh = !string.IsNullOrWhiteSpace(_latestRequests?.ErrorMessage) ||
                                             !string.IsNullOrWhiteSpace(_latestOverrides?.ErrorMessage);
                if (_isRefreshingLive || needsLiveErrorRefresh)
                {
                    bool includeOverrides = _currentLiveRefreshIncludesOverrides ||
                                            !string.IsNullOrWhiteSpace(_latestOverrides?.ErrorMessage);
                    _ = RefreshLiveStateAsync(includeOverrides: includeOverrides);
                }

                if (!string.IsNullOrWhiteSpace(_latestLastWake?.ErrorMessage) ||
                    !string.IsNullOrWhiteSpace(_latestWakeEventsError))
                {
                    _ = RefreshWakeHistoryAsync();
                }
            }
        }
        finally
        {
            _inBulkLanguageUpdate = false;
            ResumeLayoutRecursive(this);
            UpdateBannerHintWrapWidth();
            UpdateAllEmptyLabelWrapWidths();
        }
    }

    private static void SuspendLayoutRecursive(Control root)
    {
        root.SuspendLayout();
        foreach (Control child in root.Controls)
        {
            SuspendLayoutRecursive(child);
        }
    }

    private static void ResumeLayoutRecursive(Control root)
    {
        foreach (Control child in root.Controls)
        {
            ResumeLayoutRecursive(child);
        }

        root.ResumeLayout(performLayout: true);
    }

    private void PopulateIntervalCombo(ComboBox combo, int selectedIntervalMs)
    {
        combo.Items.Clear();
        int targetIndex = 0;
        for (int i = 0; i < PollIntervalValuesMs.Length; i++)
        {
            int intervalMs = PollIntervalValuesMs[i];
            combo.Items.Add(new PollIntervalOption(FormatIntervalLabel(intervalMs), intervalMs));
            if (intervalMs == selectedIntervalMs)
            {
                targetIndex = i;
            }
        }

        combo.SelectedIndex = targetIndex;
    }

    private string FormatIntervalLabel(int intervalMs) => intervalMs switch
    {
        3000 => "3 s",
        5000 => "5 s",
        10_000 => "10 s",
        30_000 => "30 s",
        _ => _strings.IntervalManual
    };

    private void SelectRefreshInterval(int intervalMs)
    {
        _selectedIntervalMs = intervalMs;

        _updatingIntervalControl = true;
        try
        {
            for (int i = 0; i < PollIntervalValuesMs.Length; i++)
            {
                bool isMatch = PollIntervalValuesMs[i] == intervalMs;
                _menuIntervalItems[i].Checked = isMatch;
                if (isMatch && _intervalCombo.SelectedIndex != i)
                {
                    _intervalCombo.SelectedIndex = i;
                }
            }
        }
        finally
        {
            _updatingIntervalControl = false;
        }

        UpdatePollingTimerState();
    }

    private async Task RefreshAllAsync(bool forceWakeHistory)
    {
        await RefreshLiveStateAsync(includeOverrides: true);
        if (forceWakeHistory)
        {
            await RefreshWakeHistoryAsync();
        }
    }

    private Task RefreshLiveStateAsync(bool includeOverrides = false, bool queueIfBusy = true)
    {
        if (IsDisposed || _isExiting || _lifetimeToken.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (_isRefreshingLive)
        {
            if (queueIfBusy)
            {
                _pendingLiveRefresh = true;
                _pendingIncludeOverrides |= includeOverrides;
            }

            return _activeLiveRefreshTask ?? Task.CompletedTask;
        }

        _isRefreshingLive = true;
        var task = RunLiveRefreshLoopAsync(includeOverrides);
        if (!task.IsCompleted)
        {
            _activeLiveRefreshTask = task;
        }

        return task;
    }

    private async Task RunLiveRefreshLoopAsync(bool initialIncludeOverrides)
    {
        try
        {
            bool nextIncludeOverrides = initialIncludeOverrides;
            while (!IsDisposed && !_isExiting && !_lifetimeToken.IsCancellationRequested)
            {
                _pendingLiveRefresh = false;
                _pendingIncludeOverrides = false;

                int version = ++_liveRefreshVersion;
                var lang = _language;
                bool fetchOverrides = nextIncludeOverrides ||
                                      _latestOverrides is null ||
                                      !string.IsNullOrWhiteSpace(_latestOverrides.ErrorMessage);
                bool fetchRequests = _isAdmin ||
                                     _latestRequests is null ||
                                     !string.IsNullOrWhiteSpace(_latestRequests.ErrorMessage);

                _currentLiveRefreshIncludesOverrides = fetchOverrides;

                if (!fetchRequests && !fetchOverrides)
                {
                    if (!_pendingLiveRefresh)
                    {
                        break;
                    }

                    nextIncludeOverrides = _pendingIncludeOverrides;
                    continue;
                }

                var requestsTask = fetchRequests
                    ? _powerCfgClient.GetRequestsAsync(_lifetimeToken, lang)
                    : null;
                var overridesTask = fetchOverrides
                    ? _powerCfgClient.GetOverridesAsync(_lifetimeToken, lang)
                    : null;

                if (requestsTask is not null && overridesTask is not null)
                {
                    await Task.WhenAll(requestsTask, overridesTask);
                }
                else if (requestsTask is not null)
                {
                    await requestsTask;
                }
                else if (overridesTask is not null)
                {
                    await overridesTask;
                }

                if (IsDisposed || _isExiting || _lifetimeToken.IsCancellationRequested)
                {
                    break;
                }

                if (version == _liveRefreshVersion && lang == _language)
                {
                    if (requestsTask is not null)
                    {
                        _latestRequests = requestsTask.Result;
                    }

                    if (overridesTask is not null)
                    {
                        _latestOverrides = overridesTask.Result;
                    }

                    _lastUpdatedTimeText = DateTime.Now.ToString("HH:mm:ss");
                    RenderLiveState();
                }

                if (!_pendingLiveRefresh)
                {
                    break;
                }

                nextIncludeOverrides = _pendingIncludeOverrides;
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
        finally
        {
            _isRefreshingLive = false;
            _currentLiveRefreshIncludesOverrides = false;
            _activeLiveRefreshTask = null;
        }
    }

    private async Task RefreshWakeHistoryAsync()
    {
        if (IsDisposed || _isExiting || _lifetimeToken.IsCancellationRequested)
        {
            return;
        }

        int version = Interlocked.Increment(ref _wakeRefreshVersion);
        var lang = _language;

        try
        {
            var lastWakeTask = _powerCfgClient.GetLastWakeAsync(_lifetimeToken, lang);
            var eventsTask = _wakeEventReader.ReadRecentWakeEventsAsync(50, _lifetimeToken, lang);

            await Task.WhenAll(lastWakeTask, eventsTask);

            if (IsDisposed || _isExiting || _lifetimeToken.IsCancellationRequested || version != Volatile.Read(ref _wakeRefreshVersion))
            {
                return;
            }

            if (lang != _language &&
                (!string.IsNullOrWhiteSpace(lastWakeTask.Result.ErrorMessage) ||
                 !string.IsNullOrWhiteSpace(eventsTask.Result.ErrorMessage)))
            {
                _ = RefreshWakeHistoryAsync();
                return;
            }

            _latestLastWake = lastWakeTask.Result;
            _latestWakeEvents = eventsTask.Result.Events;
            _latestWakeEventsError = eventsTask.Result.ErrorMessage;

            RenderWakeHistory(_latestLastWake, _latestWakeEvents, _latestWakeEventsError);
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
    }

    private void RenderLiveState()
    {
        var requests = _latestRequests;
        var overrides = _latestOverrides;

        if (overrides is not null)
        {
            RenderOverrides(overrides);
        }

        if (requests is not null)
        {
            RenderRequests(requests, overrides);
            UpdateStatusAndTray(requests);
        }

        if (_lastUpdatedTimeText is not null)
        {
            _lastUpdatedLabel.Text = _strings.UpdatedLabel(_lastUpdatedTimeText);
        }
    }

    private void RenderRequests(PowerRequestsSnapshot snapshot, PowerOverridesSnapshot? overrides)
    {
        if (!string.Equals(_lastRawRequestsOutput, snapshot.RawOutput, StringComparison.Ordinal))
        {
            _lastRawRequestsOutput = snapshot.RawOutput;
            _rawRequestsBox.Text = snapshot.RawOutput;
        }

        var signatureBuilder = new StringBuilder();
        signatureBuilder.Append(_language).Append('|')
            .Append(snapshot.RequiresElevation).Append('|')
            .Append(snapshot.UnrecognizedOutput).Append('|')
            .Append(snapshot.ErrorMessage).Append('|');
        foreach (var entry in snapshot.Entries)
        {
            var (_, combinedFlags) = FindMatchingOverrides(entry, overrides);
            signatureBuilder.Append(entry.UniqueKey).Append('=')
                .Append(combinedFlags).Append(';');
        }

        var signature = signatureBuilder.ToString();
        if (signature != _lastRequestsSignature)
        {
            _lastRequestsSignature = signature;

            string? selectedKey = _requestsListView.SelectedItems.Count > 0 &&
                                  _requestsListView.SelectedItems[0].Tag is PowerRequestEntry sel
                ? sel.UniqueKey
                : null;

            _requestsListView.BeginUpdate();
            try
            {
                _requestsListView.Items.Clear();
                foreach (var entry in snapshot.Entries)
                {
                    var (_, combinedFlags) = FindMatchingOverrides(entry, overrides);
                    var item = new ListViewItem(FormatCategory(entry.Category));
                    item.SubItems.Add(FormatCallerType(entry.CallerType));
                    item.SubItems.Add(entry.OverrideName);
                    item.SubItems.Add(BuildDetailsText(entry));
                    item.SubItems.Add(combinedFlags != OverrideRequestFlags.None ? FormatFlags(combinedFlags) : _strings.NoneLabel);
                    item.Tag = entry;

                    if (string.Equals(entry.UniqueKey, selectedKey, StringComparison.Ordinal))
                    {
                        item.Selected = true;
                    }

                    _requestsListView.Items.Add(item);
                }
            }
            finally
            {
                _requestsListView.EndUpdate();
            }
        }

        UpdateOverrideActionControlsEnabled();

        if (snapshot.RequiresElevation)
        {
            _requestsEmptyLabel.Text = _strings.RequestsNeedsElevationEmpty;
            _requestsEmptyLabel.Visible = true;
        }
        else if (!string.IsNullOrWhiteSpace(snapshot.ErrorMessage))
        {
            _requestsEmptyLabel.Text = snapshot.ErrorMessage;
            _requestsEmptyLabel.Visible = true;
        }
        else if (snapshot.UnrecognizedOutput && snapshot.Entries.Count == 0)
        {
            _requestsEmptyLabel.Text = _strings.RequestsUnrecognizedOutputEmpty;
            _requestsEmptyLabel.Visible = true;
        }
        else if (snapshot.Entries.Count == 0)
        {
            _requestsEmptyLabel.Text = _strings.RequestsNoBlockersEmpty;
            _requestsEmptyLabel.Visible = true;
        }
        else
        {
            _requestsEmptyLabel.Visible = false;
        }
    }

    private void RenderOverrides(PowerOverridesSnapshot snapshot)
    {
        var signatureBuilder = new StringBuilder();
        signatureBuilder.Append(_language).Append('|').Append(snapshot.ErrorMessage).Append('|');
        foreach (var entry in snapshot.Entries)
        {
            signatureBuilder.Append(entry.UniqueKey).Append('=').Append(entry.Flags).Append(';');
        }

        var signature = signatureBuilder.ToString();
        if (signature != _lastOverridesSignature)
        {
            _lastOverridesSignature = signature;

            string? selectedKey = _overridesListView.SelectedItems.Count > 0 &&
                                  _overridesListView.SelectedItems[0].Tag is PowerOverrideEntry sel
                ? sel.UniqueKey
                : null;

            _overridesListView.BeginUpdate();
            try
            {
                _overridesListView.Items.Clear();
                foreach (var entry in snapshot.Entries)
                {
                    var item = new ListViewItem(FormatCallerType(entry.CallerType));
                    item.SubItems.Add(entry.Name);
                    item.SubItems.Add(FormatFlags(entry.Flags));
                    item.Tag = entry;

                    if (string.Equals(entry.UniqueKey, selectedKey, StringComparison.Ordinal))
                    {
                        item.Selected = true;
                    }

                    _overridesListView.Items.Add(item);
                }
            }
            finally
            {
                _overridesListView.EndUpdate();
            }
        }

        UpdateOverrideActionControlsEnabled();

        if (!string.IsNullOrWhiteSpace(snapshot.ErrorMessage))
        {
            _overridesEmptyLabel.Text = snapshot.ErrorMessage;
            _overridesEmptyLabel.Visible = true;
        }
        else if (snapshot.Entries.Count == 0)
        {
            _overridesEmptyLabel.Text = _strings.NoOverridesEmpty;
            _overridesEmptyLabel.Visible = true;
        }
        else
        {
            _overridesEmptyLabel.Visible = false;
        }
    }

    private void RenderWakeHistory(
        LastWakeSnapshot lastWake,
        IReadOnlyList<WakeHistoryEvent> events,
        string? eventsError)
    {
        if (!string.Equals(_lastRawLastWakeOutput, lastWake.RawOutput, StringComparison.Ordinal))
        {
            _lastRawLastWakeOutput = lastWake.RawOutput;
            _rawLastWakeBox.Text = lastWake.RawOutput;
        }

        _lastWakeSummaryLabel.Text = _strings.LastWakeSummary(lastWake.WakeHistoryCount, lastWake.WakeSourceCount);

        var wakeSig = $"{_language}|{lastWake.ErrorMessage}|{lastWake.RawOutput}";
        if (wakeSig != _lastWakeSignature)
        {
            _lastWakeSignature = wakeSig;
            _lastWakeSourcesListView.BeginUpdate();
            try
            {
                _lastWakeSourcesListView.Items.Clear();
                foreach (var src in lastWake.Sources)
                {
                    var item = new ListViewItem(src.GetDisplayName(_strings.UnknownSourceFallback));
                    item.SubItems.Add(string.IsNullOrWhiteSpace(src.Type) ? "-" : src.Type);
                    item.SubItems.Add(src.Description ?? "-");
                    item.SubItems.Add(src.Manufacturer ?? "-");
                    item.SubItems.Add(src.InstancePath ?? "-");
                    _lastWakeSourcesListView.Items.Add(item);
                }
            }
            finally
            {
                _lastWakeSourcesListView.EndUpdate();
            }
        }

        if (!string.IsNullOrWhiteSpace(lastWake.ErrorMessage))
        {
            _lastWakeEmptyLabel.Text = lastWake.ErrorMessage;
            _lastWakeEmptyLabel.Visible = true;
        }
        else if (lastWake.Sources.Count == 0)
        {
            _lastWakeEmptyLabel.Text = lastWake.WakeHistoryCount == 0
                ? _strings.LastWakeCountZero
                : _strings.LastWakeSourceCountZero;
            _lastWakeEmptyLabel.Visible = true;
        }
        else
        {
            _lastWakeEmptyLabel.Visible = false;
        }

        var formattedEvents = new List<(WakeHistoryEvent Event, string Summary, string Details)>(events.Count);
        var evSigBuilder = new StringBuilder();
        evSigBuilder.Append(_language).Append('|').Append(eventsError).Append('|');
        foreach (var ev in events)
        {
            var (localizedSummary, localizedDetails) = ev.FormatLocalized(_language);
            formattedEvents.Add((ev, localizedSummary, localizedDetails));
            evSigBuilder.Append(ev.WakeTime.UtcTicks).Append(':').Append(ev.EventId).Append(':')
                .Append(localizedSummary).Append(':').Append(localizedDetails).Append(';');
        }

        var evSig = evSigBuilder.ToString();
        if (evSig != _lastEventsSignature)
        {
            _lastEventsSignature = evSig;
            _wakeEventsListView.BeginUpdate();
            try
            {
                _wakeEventsListView.Items.Clear();
                foreach (var (ev, localizedSummary, localizedDetails) in formattedEvents)
                {
                    var item = new ListViewItem(ev.WakeTime.ToString("yyyy-MM-dd HH:mm:ss"));
                    item.SubItems.Add(ev.SleepTime.HasValue ? ev.SleepTime.Value.ToString("yyyy-MM-dd HH:mm:ss") : "-");
                    item.SubItems.Add(localizedSummary);
                    item.SubItems.Add($"{ev.Provider} ({ev.EventId})");
                    item.SubItems.Add(localizedDetails);
                    _wakeEventsListView.Items.Add(item);
                }
            }
            finally
            {
                _wakeEventsListView.EndUpdate();
            }
        }

        if (!string.IsNullOrWhiteSpace(eventsError))
        {
            _wakeEventsEmptyLabel.Text = eventsError;
            _wakeEventsEmptyLabel.Visible = true;
        }
        else if (events.Count == 0)
        {
            _wakeEventsEmptyLabel.Text = _strings.NoWakeEventsEmpty;
            _wakeEventsEmptyLabel.Visible = true;
        }
        else
        {
            _wakeEventsEmptyLabel.Visible = false;
        }
    }

    private void UpdateStatusAndTray(PowerRequestsSnapshot snapshot)
    {
        TrayIconState iconState;
        string badgeText;
        Color badgeBack;
        Color badgeFore;
        string tooltip;

        if (snapshot.RequiresElevation)
        {
            iconState = TrayIconState.NeedsElevation;
            badgeText = _strings.RequiresAdminStatus;
            badgeBack = _palette.WarningBg;
            badgeFore = _palette.WarningFg;
            tooltip = _strings.TrayTooltipNeedsAdmin;
        }
        else if (!string.IsNullOrWhiteSpace(snapshot.ErrorMessage))
        {
            iconState = TrayIconState.NeedsElevation;
            badgeText = _strings.PowerCfgReadErrorStatus;
            badgeBack = _palette.DangerBg;
            badgeFore = _palette.DangerFg;
            tooltip = _strings.TrayTooltipReadError;
        }
        else if (snapshot.UnrecognizedOutput)
        {
            iconState = TrayIconState.NeedsElevation;
            badgeText = _strings.PowerCfgUnrecognizedOutputStatus;
            badgeBack = _palette.WarningBg;
            badgeFore = _palette.WarningFg;
            tooltip = _strings.TrayTooltipUnrecognizedOutput;
        }
        else if (snapshot.Entries.Count == 0)
        {
            iconState = TrayIconState.Clear;
            badgeText = _strings.NoBlockersStatus;
            badgeBack = _palette.SuccessBg;
            badgeFore = _palette.SuccessFg;
            tooltip = _strings.TrayTooltipNoBlockers;
        }
        else
        {
            iconState = TrayIconState.Blocked;
            badgeText = _strings.ActiveBlockersBadge(snapshot.Entries.Count);
            badgeBack = _palette.WarningBg;
            badgeFore = _palette.WarningFg;
            var firstName = snapshot.Entries[0].OverrideName;
            tooltip = snapshot.Entries.Count == 1
                ? _strings.TrayTooltipSingleBlocker(firstName)
                : _strings.TrayTooltipMultipleBlockers(snapshot.Entries.Count, firstName);
        }

        if (!string.Equals(_lastStatusBadgeText, badgeText, StringComparison.Ordinal))
        {
            _lastStatusBadgeText = badgeText;
            _statusBadgeLabel.Text = badgeText;
        }

        if (_lastStatusBadgeBackColor != badgeBack)
        {
            _lastStatusBadgeBackColor = badgeBack;
            _statusBadgeLabel.BackColor = badgeBack;
        }

        if (_lastStatusBadgeForeColor != badgeFore)
        {
            _lastStatusBadgeForeColor = badgeFore;
            _statusBadgeLabel.ForeColor = badgeFore;
        }

        if (_lastTrayIconState != iconState)
        {
            _lastTrayIconState = iconState;
            _notifyIcon.Icon = _trayIcons.GetIcon(iconState);
        }

        var clampedTooltip = ClampTooltip(tooltip);
        if (!string.Equals(_lastTrayTooltip, clampedTooltip, StringComparison.Ordinal))
        {
            _lastTrayTooltip = clampedTooltip;
            _notifyIcon.Text = clampedTooltip;
        }
    }

    private void UpdateLastUpdatedLabelMinWidth()
    {
        int width = TextRenderer.MeasureText(_strings.UpdatedLabel("00:00:00"), _lastUpdatedLabel.Font).Width + 4;
        if (_lastUpdatedLabel.MinimumSize.Width != width)
        {
            _lastUpdatedLabel.MinimumSize = new Size(width, 0);
        }
    }

    private void UpdateOverrideActionControlsEnabled()
    {
        bool busy = _overrideOperationInProgress;
        bool hasReqSelection = !busy && _requestsListView.SelectedItems.Count > 0;
        bool hasOverrideSelection = !busy && _overridesListView.SelectedItems.Count > 0;

        _addOverrideForSelectedButton.Enabled = hasReqSelection;
        _pickAppAddOverrideButton.Enabled = !busy;
        _requestsCtxAddOverride.Enabled = hasReqSelection;

        _addOverrideButton.Enabled = !busy;
        _editOverrideButton.Enabled = hasOverrideSelection;
        _deleteOverrideButton.Enabled = hasOverrideSelection;
        _overridesCtxEdit.Enabled = hasOverrideSelection;
        _overridesCtxDelete.Enabled = hasOverrideSelection;

        _menuAddOverrideItem.Enabled = !busy;
    }

    private async Task OpenOverrideDialogForSelectedRequestAsync()
    {
        if (_overrideOperationInProgress || IsDisposed || _isExiting ||
            _requestsListView.SelectedItems.Count == 0 ||
            _requestsListView.SelectedItems[0].Tag is not PowerRequestEntry entry)
        {
            return;
        }

        var (preferredName, combinedFlags) = FindMatchingOverrides(entry, _latestOverrides);
        await OpenOverrideDialogAsync(
            requestEntry: entry,
            preExistingFlags: combinedFlags,
            initialTargetName: preferredName);
    }

    private async Task EditSelectedOverrideAsync()
    {
        if (_overrideOperationInProgress || IsDisposed || _isExiting ||
            _overridesListView.SelectedItems.Count == 0 ||
            _overridesListView.SelectedItems[0].Tag is not PowerOverrideEntry entry)
        {
            return;
        }

        await OpenOverrideDialogAsync(existingOverride: entry);
    }

    private async Task OpenOverrideDialogAsync(
        PowerRequestEntry? requestEntry = null,
        PowerOverrideEntry? existingOverride = null,
        OverrideRequestFlags preExistingFlags = OverrideRequestFlags.None,
        string? initialTargetName = null)
    {
        if (_overrideOperationInProgress || IsDisposed || _isExiting)
        {
            return;
        }

        _overrideOperationInProgress = true;
        UpdateOverrideActionControlsEnabled();
        try
        {
            using var dialog = new OverrideDialog(
                _palette,
                _isAdmin,
                requestEntry,
                existingOverride,
                preExistingFlags,
                _language,
                existingOverrides: _latestOverrides?.Entries,
                initialTargetName: initialTargetName);
            if (dialog.ShowDialog(this) != DialogResult.OK || IsDisposed || _isExiting)
            {
                return;
            }

            await ExecuteOverrideCommandCoreAsync(dialog.BuiltArguments);
        }
        finally
        {
            _overrideOperationInProgress = false;
            if (!IsDisposed)
            {
                UpdateOverrideActionControlsEnabled();
            }
        }
    }

    private async Task DeleteSelectedOverrideAsync()
    {
        if (_overrideOperationInProgress || IsDisposed || _isExiting ||
            _overridesListView.SelectedItems.Count == 0 ||
            _overridesListView.SelectedItems[0].Tag is not PowerOverrideEntry entry)
        {
            return;
        }

        _overrideOperationInProgress = true;
        UpdateOverrideActionControlsEnabled();
        try
        {
            var confirm = MessageBox.Show(
                this,
                _strings.DeleteOverrideConfirm(FormatCallerType(entry.CallerType), entry.Name),
                _strings.DeleteOverrideTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes || IsDisposed || _isExiting)
            {
                return;
            }

            IReadOnlyList<string> args;
            try
            {
                args = PowerCfgCommandBuilder.BuildRemoveOverrideArguments(entry.CallerType, entry.Name, _language);
            }
            catch (ArgumentException ex)
            {
                if (!IsDisposed)
                {
                    MessageBox.Show(
                        this,
                        $"{_strings.ApplyOverrideErrorLead}\n\n{ex.Message}",
                        _strings.ApplyOverrideErrorTitle,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }

                return;
            }

            await ExecuteOverrideCommandCoreAsync(args);
        }
        finally
        {
            _overrideOperationInProgress = false;
            if (!IsDisposed)
            {
                UpdateOverrideActionControlsEnabled();
            }
        }
    }

    private async Task ExecuteOverrideCommandCoreAsync(IReadOnlyList<string> args)
    {
        UseWaitCursor = true;
        try
        {
            var result = await _powerCfgClient.ApplyOverrideAsync(args, _lifetimeToken, _language);
            if (result.CancelledByUser || IsDisposed || _isExiting)
            {
                return;
            }

            if (!result.IsSuccess)
            {
                var details = !string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? result.ErrorMessage
                    : !string.IsNullOrWhiteSpace(result.StandardError)
                        ? result.StandardError
                        : !string.IsNullOrWhiteSpace(result.StandardOutput)
                            ? result.StandardOutput
                            : _strings.CommandFailedWithExitCode(result.ExitCode);

                MessageBox.Show(
                    this,
                    $"{_strings.ApplyOverrideErrorLead}\n\n{details}",
                    _strings.ApplyOverrideErrorTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            await RefreshLiveStateAsync(includeOverrides: true);
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                MessageBox.Show(
                    this,
                    $"{_strings.ApplyOverrideErrorLead}\n\n{ex.Message}",
                    _strings.ApplyOverrideErrorTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                UseWaitCursor = false;
            }
        }
    }

    private void CopySelectedRequestField(bool useRawCaller)
    {
        if (_requestsListView.SelectedItems.Count == 0 ||
            _requestsListView.SelectedItems[0].Tag is not PowerRequestEntry entry)
        {
            return;
        }

        var text = useRawCaller
            ? (entry.SecondaryIdentifier ?? entry.RawCaller)
            : entry.OverrideName;
        if (!string.IsNullOrEmpty(text))
        {
            TryCopyToClipboard(text);
        }
    }

    private void CopySelectedOverrideName()
    {
        if (_overridesListView.SelectedItems.Count == 0 ||
            _overridesListView.SelectedItems[0].Tag is not PowerOverrideEntry entry)
        {
            return;
        }

        if (!string.IsNullOrEmpty(entry.Name))
        {
            TryCopyToClipboard(entry.Name);
        }
    }

    private static void TryCopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException)
        {
        }
        catch (ThreadStateException)
        {
        }
    }

    private void OnRestartElevatedClick()
    {
        if (PrivilegeHelper.TryRestartElevated(out var errorMessage, _language))
        {
            _isExiting = true;
            _notifyIcon.Visible = false;
            _singleInstanceGuard.Dispose();
            Application.Exit();
            return;
        }

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            MessageBox.Show(this, errorMessage, _strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RefreshStartupStatusAsync()
    {
        try
        {
            _startupStatus = await _startupService.GetStatusAsync(_lifetimeToken, _language);
            if (!IsDisposed && !_isExiting)
            {
                RenderStartupStatus();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
        finally
        {
            _startupStatusLoaded = true;
            if (!IsDisposed && !_isExiting && !_startupOperationInProgress)
            {
                SetStartupControlsEnabled(true);
            }
        }
    }

    private void RenderStartupStatus()
    {
        _updatingStartupControls = true;
        try
        {
            _autostartCheckBox.Checked = _startupStatus.IsAutostartEnabled;
            _menuAutostartItem.Checked = _startupStatus.IsAutostartEnabled;
            _menuAlwaysAdminItem.Checked = _startupStatus.IsAlwaysRunAsAdminEnabled;

            _alwaysAdminButton.Text = _startupStatus.IsAlwaysRunAsAdminEnabled
                ? _strings.AlwaysAdminDisableButton
                : _strings.AlwaysAdminEnableButton;

            if (!_isAdmin)
            {
                _startupAdminBanner.BackColor = _palette.WarningBg;
                _adminHintLabel.ForeColor = _palette.WarningFg;
                _adminHintLabel.Text = _startupStatus.IsAlwaysRunAsAdminEnabled
                    ? _strings.HintNonAdminAlwaysOn
                    : _strings.HintNonAdmin;
            }
            else if (_startupStatus.IsAlwaysRunAsAdminEnabled)
            {
                _startupAdminBanner.BackColor = _palette.CardBg;
                _adminHintLabel.ForeColor = _palette.SuccessFg;
                _adminHintLabel.Text = _strings.HintAdminAlwaysOn;
            }
            else
            {
                _startupAdminBanner.BackColor = _palette.CardBg;
                _adminHintLabel.ForeColor = _palette.TextSecondary;
                _adminHintLabel.Text = _strings.HintAdminAlwaysOff;
            }
        }
        finally
        {
            _updatingStartupControls = false;
            if (!_inBulkLanguageUpdate)
            {
                UpdateBannerHintWrapWidth();
            }
        }
    }

    private void ScheduleBannerHintWrapWidthUpdate()
    {
        if (_bannerWrapUpdatePending || !IsHandleCreated || IsShuttingDown)
        {
            return;
        }

        _bannerWrapUpdatePending = true;
        try
        {
            BeginInvoke(() =>
            {
                _bannerWrapUpdatePending = false;
                if (!IsShuttingDown)
                {
                    UpdateBannerHintWrapWidth();
                }
            });
        }
        catch (InvalidOperationException) when (IsShuttingDown)
        {
            _bannerWrapUpdatePending = false;
        }
        catch (Exception ex)
        {
            _bannerWrapUpdatePending = false;
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
    }

    private void UpdateBannerHintWrapWidth()
    {
        if (_inBulkLanguageUpdate ||
            !Visible ||
            WindowState == FormWindowState.Minimized ||
            _startupAdminBanner.ClientSize.Width <= _startupAdminBanner.Padding.Horizontal)
        {
            return;
        }

        int availableWidth = Math.Max(
            140,
            _startupAdminBanner.ClientSize.Width
            - _startupAdminBanner.Padding.Horizontal
            - _startupControlsFlow.Width
            - _startupControlsFlow.Margin.Horizontal
            - _adminHintLabel.Margin.Horizontal
            - 4);

        bool maxWidthChanged = _adminHintLabel.MaximumSize.Width != availableWidth;
        bool heightCollapsed = !string.IsNullOrEmpty(_adminHintLabel.Text) && _adminHintLabel.Height <= 0;
        if (maxWidthChanged || heightCollapsed)
        {
            if (maxWidthChanged)
            {
                _adminHintLabel.MaximumSize = new Size(availableWidth, 0);
            }

            _startupAdminBanner.PerformLayout();
            _mainLayout.PerformLayout();
        }
    }

    private async Task ToggleAutostartAsync(bool? explicitTarget = null)
    {
        if (_updatingStartupControls || _startupOperationInProgress || !_startupStatusLoaded || IsDisposed || _isExiting)
        {
            return;
        }

        bool targetEnabled = explicitTarget ?? !_startupStatus.IsAutostartEnabled;
        bool statusApplied = false;
        _startupOperationInProgress = true;
        SetStartupControlsEnabled(false);
        UseWaitCursor = true;

        try
        {
            var (result, updatedStatus) = await _startupService.SetAutostartWithStatusAsync(
                targetEnabled,
                _startupStatus.IsAlwaysRunAsAdminEnabled,
                _lifetimeToken,
                _language);

            if (updatedStatus is not null && !IsDisposed && !_isExiting)
            {
                _startupStatus = updatedStatus;
                RenderStartupStatus();
                statusApplied = true;
            }

            if (!result.IsSuccess && !result.CancelledByUser && !IsDisposed)
            {
                ShowStartupCommandError(_strings.AutostartChangeErrorLead, result);
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                MessageBox.Show(this, ex.Message, _strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (!statusApplied && !IsDisposed && !_isExiting && !_lifetimeToken.IsCancellationRequested)
            {
                await RefreshStartupStatusAsync();
            }

            _startupOperationInProgress = false;
            if (!IsDisposed)
            {
                SetStartupControlsEnabled(true);
                UseWaitCursor = false;
            }
        }
    }

    private async Task ToggleAlwaysRunAsAdminAsync()
    {
        if (_updatingStartupControls || _startupOperationInProgress || !_startupStatusLoaded || IsDisposed || _isExiting)
        {
            return;
        }

        bool targetEnabled = !_startupStatus.IsAlwaysRunAsAdminEnabled;
        bool shouldOfferRestart = false;
        bool statusApplied = false;

        _startupOperationInProgress = true;
        SetStartupControlsEnabled(false);
        UseWaitCursor = true;

        try
        {
            var (result, updatedStatus) = await _startupService.SetAlwaysRunAsAdminWithStatusAsync(
                targetEnabled,
                _lifetimeToken,
                _language,
                knownStatus: _startupStatus);

            if (updatedStatus is not null && !IsDisposed && !_isExiting)
            {
                _startupStatus = updatedStatus;
                RenderStartupStatus();
                statusApplied = true;
            }

            if (!result.IsSuccess)
            {
                if (!result.CancelledByUser && !IsDisposed)
                {
                    ShowStartupCommandError(_strings.AlwaysAdminChangeErrorLead, result);
                }
            }
            else if (targetEnabled && !_isAdmin)
            {
                shouldOfferRestart = true;
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown)
        {
        }
        catch (ObjectDisposedException) when (IsShuttingDown)
        {
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                MessageBox.Show(this, ex.Message, _strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (!statusApplied && !IsDisposed && !_isExiting && !_lifetimeToken.IsCancellationRequested)
            {
                await RefreshStartupStatusAsync();
            }

            _startupOperationInProgress = false;
            if (!IsDisposed)
            {
                SetStartupControlsEnabled(true);
                UseWaitCursor = false;
            }
        }

        if (shouldOfferRestart && !IsDisposed)
        {
            var answer = MessageBox.Show(
                this,
                _strings.AlwaysAdminRestartPrompt,
                _strings.AppTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (answer == DialogResult.Yes)
            {
                OnRestartElevatedClick();
            }
        }
    }

    private void SetStartupControlsEnabled(bool enabled, bool includeRestartButton = true)
    {
        _autostartCheckBox.Enabled = enabled;
        _alwaysAdminButton.Enabled = enabled;
        _menuAutostartItem.Enabled = enabled;
        _menuAlwaysAdminItem.Enabled = enabled;
        if (includeRestartButton)
        {
            _restartElevatedButton.Enabled = enabled;
        }
    }

    private void ShowStartupCommandError(string title, CommandExecutionResult result)
    {
        var details = !string.IsNullOrWhiteSpace(result.ErrorMessage)
            ? result.ErrorMessage
            : !string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardError
                : !string.IsNullOrWhiteSpace(result.StandardOutput)
                    ? result.StandardOutput
                    : _strings.CommandFailedWithExitCode(result.ExitCode);

        MessageBox.Show(this, $"{title}\n\n{details}", _strings.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void HideToTray()
    {
        Hide();
        _menuShowHideItem.Text = _strings.MenuShowWindow;
        UpdatePollingTimerState();
    }

    private void ShowFromTray()
    {
        if (IsDisposed || _isExiting)
        {
            return;
        }

        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        UpdateBannerHintWrapWidth();
        Activate();
        _menuShowHideItem.Text = _strings.MenuHideToTray;
        UpdatePollingTimerState();
        _ = RefreshLiveStateAsync(includeOverrides: true);
    }

    private void ToggleVisibilityFromTray()
    {
        if (Visible && WindowState != FormWindowState.Minimized)
        {
            HideToTray();
        }
        else
        {
            ShowFromTray();
        }
    }

    private void ExitApplication()
    {
        _isExiting = true;
        _notifyIcon.Visible = false;
        Close();
    }

    private void UpdatePollingTimerState()
    {
        // Bez uprawnień admina powercfg /requests wymaga UAC, więc nie odpytujemy w pętli co 3 s.
        if (!_isAdmin || _selectedIntervalMs <= 0)
        {
            _pollTimer.Stop();
            return;
        }

        int effectiveInterval = Visible
            ? _selectedIntervalMs
            : Math.Max(_selectedIntervalMs, TrayHiddenPollMinMs);

        _pollTimer.Interval = effectiveInterval;
        if (!_pollTimer.Enabled)
        {
            _pollTimer.Start();
        }
    }

    private static (string? PreferredTargetName, OverrideRequestFlags CombinedFlags) FindMatchingOverrides(
        PowerRequestEntry request,
        PowerOverridesSnapshot? overrides)
    {
        if (overrides is null)
        {
            return (null, OverrideRequestFlags.None);
        }

        OverrideRequestFlags combined = OverrideRequestFlags.None;
        string? primaryMatchName = null;
        string? secondaryMatchName = null;

        foreach (var ov in overrides.Entries)
        {
            if (ov.CallerType != request.CallerType)
            {
                continue;
            }

            if (string.Equals(ov.Name, request.OverrideName, StringComparison.OrdinalIgnoreCase))
            {
                combined |= ov.Flags;
                primaryMatchName ??= ov.Name;
            }
            else if (!string.IsNullOrEmpty(request.SecondaryIdentifier) &&
                     string.Equals(ov.Name, request.SecondaryIdentifier, StringComparison.OrdinalIgnoreCase))
            {
                combined |= ov.Flags;
                secondaryMatchName ??= ov.Name;
            }
        }

        return (primaryMatchName ?? secondaryMatchName, combined);
    }

    private static string BuildDetailsText(PowerRequestEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.Reason) && !string.IsNullOrWhiteSpace(entry.SecondaryIdentifier))
        {
            return $"{entry.Reason} ({entry.SecondaryIdentifier})";
        }

        return entry.Reason ?? entry.SecondaryIdentifier ?? entry.RawCaller;
    }

    private string FormatCategory(PowerRequestCategory category) => category switch
    {
        PowerRequestCategory.Display => "DISPLAY",
        PowerRequestCategory.System => "SYSTEM",
        PowerRequestCategory.AwayMode => "AWAYMODE",
        PowerRequestCategory.Execution => "EXECUTION",
        PowerRequestCategory.PerfBoost => "PERFBOOST",
        PowerRequestCategory.ActiveLockScreen => "LOCKSCREEN",
        _ => _strings.CategoryOther
    };

    private string FormatCallerType(PowerCallerType callerType) => callerType switch
    {
        PowerCallerType.Process => "PROCESS",
        PowerCallerType.Service => "SERVICE",
        PowerCallerType.Driver => "DRIVER",
        _ => _strings.CategoryOther
    };

    private string FormatFlags(OverrideRequestFlags flags)
    {
        var list = new List<string>(3);
        if (flags.HasFlag(OverrideRequestFlags.Display))
        {
            list.Add("DISPLAY");
        }

        if (flags.HasFlag(OverrideRequestFlags.System))
        {
            list.Add("SYSTEM");
        }

        if (flags.HasFlag(OverrideRequestFlags.AwayMode))
        {
            list.Add("AWAYMODE");
        }

        return list.Count > 0 ? string.Join(" ", list) : _strings.NoneLabel;
    }

    private static TableLayoutPanel CreateAlignedRow(params Control[] controls)
    {
        var row = new TableLayoutPanel
        {
            Anchor = AnchorStyles.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = controls.Length,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        for (int i = 0; i < controls.Length; i++)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            controls[i].Anchor = AnchorStyles.Left;
            row.Controls.Add(controls[i], i, 0);
        }

        return row;
    }

    private static string EscapeMnemonic(string text) =>
        text.Replace("&", "&&", StringComparison.Ordinal);

    private static string ClampTooltip(string text) =>
        text.Length <= MaxTrayTooltipLength
            ? text
            : text[..(MaxTrayTooltipLength - 3)] + "...";

    private sealed record PollIntervalOption(string Label, int IntervalMs)
    {
        public override string ToString() => Label;
    }
}
