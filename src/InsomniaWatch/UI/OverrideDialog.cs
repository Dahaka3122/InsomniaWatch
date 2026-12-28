using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Services;

namespace InsomniaWatch.UI;

/// <summary>
/// Okno wyboru aplikacji oraz konfiguracji wyjątku <c>powercfg /requestsoverride</c>.
/// </summary>
public sealed class OverrideDialog : Form
{
    private readonly AppPalette _palette;
    private readonly AppStrings _strings;
    private readonly bool _isAdmin;
    private readonly bool _isEditMode;
    private readonly PowerRequestEntry? _requestEntry;
    private readonly string? _primaryIdentifier;
    private readonly string? _alternateIdentifier;
    private readonly Dictionary<(PowerCallerType CallerType, string Name), OverrideRequestFlags> _existingOverridesMap;

    private readonly Panel _scrollHost;
    private readonly TableLayoutPanel _rootLayout;
    private readonly FlowLayoutPanel _flagsFlow;
    private readonly GroupBox _pickerGroup;
    private readonly TextBox _searchBox;
    private readonly DoubleBufferedListView _appsListView;
    private readonly Button _refreshAppsButton;
    private readonly Button _browseExeButton;

    private readonly ComboBox _callerTypeCombo;
    private readonly TextBox _targetNameBox;
    private readonly Button _useAltIdButton;
    private readonly CheckBox _displayCheck;
    private readonly CheckBox _systemCheck;
    private readonly CheckBox _awayModeCheck;
    private readonly TextBox _commandPreviewBox;
    private readonly Label _hintLabel;
    private readonly Label _validationLabel;
    private readonly Button _applyButton;
    private readonly Button _cancelButton;
    private readonly List<IDisposable> _ownedResources = [];
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly CancellationToken _lifetimeToken;
    private readonly System.Windows.Forms.Timer _filterDebounceTimer;

    private IReadOnlyList<RunningAppItem> _allRunningApps = Array.Empty<RunningAppItem>();
    private bool _loadingApps;
    private bool _initializing = true;
    private bool _updatingSelection;
    private bool _flagsLoadedFromExistingOverride;
    private bool _disposed;
    private Rectangle _lastAppliedWorkArea;
    private int _lastAppliedDpi;
    private bool _applyingLayout;

    private bool IsShuttingDown => _disposed || IsDisposed || _lifetimeToken.IsCancellationRequested;

    public IReadOnlyList<string> BuiltArguments { get; private set; } = Array.Empty<string>();

    public OverrideDialog(
        AppPalette palette,
        bool isAdmin,
        PowerRequestEntry? requestEntry = null,
        PowerOverrideEntry? existingOverride = null,
        OverrideRequestFlags preExistingFlags = OverrideRequestFlags.None,
        AppLanguage language = AppLanguage.Polish,
        IReadOnlyList<PowerOverrideEntry>? existingOverrides = null,
        string? initialTargetName = null)
    {
        _lifetimeToken = _lifetimeCts.Token;
        _palette = palette;
        _strings = AppStrings.For(language);
        _isAdmin = isAdmin;
        _requestEntry = requestEntry;
        _primaryIdentifier = requestEntry?.OverrideName;
        _alternateIdentifier = requestEntry?.SecondaryIdentifier;
        _existingOverridesMap = BuildExistingOverridesMap(existingOverrides);

        bool isEditMode = existingOverride is not null;
        _isEditMode = isEditMode;

        _filterDebounceTimer = new System.Windows.Forms.Timer { Interval = 80 };
        _filterDebounceTimer.Tick += (_, _) =>
        {
            _filterDebounceTimer.Stop();
            if (!IsShuttingDown)
            {
                PopulateAppsList();
            }
        };

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = isEditMode ? _strings.DialogTitleEdit : _strings.DialogTitleAdd;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = isEditMode ? new Size(700, 320) : new Size(700, 650);
        Font = TrackResource(new Font("Segoe UI", 9.5f));
        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;

        _scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true
        };
        _scrollHost.SuspendLayout();
        Controls.Add(_scrollHost);

        _rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 4
        };
        _rootLayout.SuspendLayout();
        _rootLayout.RowStyles.Add(new RowStyle(isEditMode ? SizeType.AutoSize : SizeType.Percent, 100f));
        _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _scrollHost.Controls.Add(_rootLayout);

        // Sekcja wyboru uruchomionej aplikacji
        _pickerGroup = new GroupBox
        {
            Text = _strings.GrpPickRunningApp,
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Margin = isEditMode ? new Padding(0) : new Padding(3),
            MinimumSize = isEditMode ? Size.Empty : new Size(0, LogicalToDeviceUnits(140)),
            Visible = !isEditMode,
            ForeColor = _palette.TextPrimary
        };
        _pickerGroup.SuspendLayout();
        _rootLayout.Controls.Add(_pickerGroup, 0, 0);

        var pickerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        pickerLayout.SuspendLayout();
        pickerLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pickerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        _pickerGroup.Controls.Add(pickerLayout);

        var searchRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(0)
        };
        searchRow.SuspendLayout();
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _searchBox = new TextBox
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0),
            PlaceholderText = _strings.SearchAppsPlaceholder,
            BackColor = _palette.InputBg,
            ForeColor = _palette.TextPrimary
        };
        _searchBox.TextChanged += (_, _) =>
        {
            if (_initializing || IsShuttingDown)
            {
                return;
            }

            _filterDebounceTimer.Stop();
            _filterDebounceTimer.Start();
        };

        _refreshAppsButton = new Button
        {
            Text = _strings.BtnRefreshApps,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(8, 0, 0, 0)
        };
        _refreshAppsButton.Click += async (_, _) => await ReloadRunningAppsAsync();

        _browseExeButton = new Button
        {
            Text = _strings.BtnBrowseExe,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(6, 0, 0, 0)
        };
        _browseExeButton.Click += OnBrowseExeClick;

        searchRow.Controls.Add(_searchBox, 0, 0);
        searchRow.Controls.Add(_refreshAppsButton, 1, 0);
        searchRow.Controls.Add(_browseExeButton, 2, 0);
        pickerLayout.Controls.Add(searchRow, 0, 0);

        _appsListView = new DoubleBufferedListView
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
        _appsListView.Columns.Add(_strings.ColProcessExe, 180);
        _appsListView.Columns.Add(_strings.ColAppWindow, 330);
        _appsListView.Columns.Add(_strings.ColInstances, 75, HorizontalAlignment.Right);
        _appsListView.SelectedIndexChanged += OnAppSelectionChanged;
        _appsListView.DoubleClick += (_, _) =>
        {
            if (_appsListView.SelectedItems.Count > 0)
            {
                _systemCheck?.Focus();
            }
        };
        pickerLayout.Controls.Add(_appsListView, 0, 1);

        // Sekcja parametrów wyjątku
        var configGroup = new GroupBox
        {
            Text = _strings.GrpOverrideParams,
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 8, 10, 12),
            Margin = new Padding(0, isEditMode ? 0 : 10, 0, 0),
            ForeColor = _palette.TextPrimary
        };
        configGroup.SuspendLayout();
        _rootLayout.Controls.Add(configGroup, 0, 1);

        var configGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 4,
            Margin = new Padding(0)
        };
        configGrid.SuspendLayout();
        configGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        configGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        configGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        configGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        configGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        configGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        configGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        configGroup.Controls.Add(configGrid);

        configGrid.Controls.Add(CreateFieldLabel(_strings.LblCallerType), 0, 0);
        _callerTypeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 140,
            Enabled = !isEditMode,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 3, 0, 3),
            BackColor = _palette.InputBg,
            ForeColor = _palette.TextPrimary
        };
        _callerTypeCombo.Items.AddRange(["PROCESS", "SERVICE", "DRIVER"]);
        _callerTypeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_initializing || _updatingSelection)
            {
                return;
            }

            UpdatePreviewAndValidation();
        };
        configGrid.Controls.Add(_callerTypeCombo, 1, 0);

        configGrid.Controls.Add(CreateFieldLabel(_strings.LblTargetName), 0, 1);
        _targetNameBox = new TextBox
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            ReadOnly = isEditMode,
            Margin = new Padding(0, 3, 0, 3),
            PlaceholderText = _strings.TargetNamePlaceholder,
            BackColor = isEditMode ? _palette.CardBg : _palette.InputBg,
            ForeColor = _palette.TextPrimary
        };
        _targetNameBox.TextChanged += (_, _) =>
        {
            if (_initializing || _updatingSelection)
            {
                return;
            }

            UpdatePreviewAndValidation();
        };
        configGrid.Controls.Add(_targetNameBox, 1, 1);

        _useAltIdButton = new Button
        {
            Text = _strings.BtnUseAltId,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Visible = !isEditMode && !string.IsNullOrWhiteSpace(_alternateIdentifier),
            Margin = new Padding(8, 3, 0, 3)
        };
        _useAltIdButton.Click += OnUseAlternateIdentifierClick;
        configGrid.Controls.Add(_useAltIdButton, 2, 1);

        configGrid.Controls.Add(CreateFieldLabel(_strings.LblIgnoreRequests), 0, 2);
        _flagsFlow = new FlowLayoutPanel
        {
            Anchor = AnchorStyles.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            MaximumSize = new Size(510, 0),
            Margin = new Padding(0, 3, 0, 3),
            Padding = new Padding(0)
        };
        _flagsFlow.SuspendLayout();
        _displayCheck = new CheckBox { Text = _strings.ChkDisplayDesc, AutoSize = true, Margin = new Padding(0, 0, 14, 0) };
        _systemCheck = new CheckBox { Text = _strings.ChkSystemDesc, AutoSize = true, Margin = new Padding(0, 0, 14, 0) };
        _awayModeCheck = new CheckBox { Text = _strings.ChkAwayModeDesc, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        _displayCheck.CheckedChanged += OnFlagCheckChanged;
        _systemCheck.CheckedChanged += OnFlagCheckChanged;
        _awayModeCheck.CheckedChanged += OnFlagCheckChanged;
        _flagsFlow.Controls.AddRange([_displayCheck, _systemCheck, _awayModeCheck]);
        configGrid.Controls.Add(_flagsFlow, 1, 2);
        configGrid.SetColumnSpan(_flagsFlow, 2);

        configGrid.Controls.Add(CreateFieldLabel(_strings.LblCommand), 0, 3);
        _commandPreviewBox = new TextBox
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            ReadOnly = true,
            Margin = new Padding(0, 3, 0, 3),
            Font = TrackResource(new Font("Consolas", 9f)),
            BackColor = _palette.CardBg,
            ForeColor = _palette.TextPrimary
        };
        configGrid.Controls.Add(_commandPreviewBox, 1, 3);
        configGrid.SetColumnSpan(_commandPreviewBox, 2);

        // Sekcja podpowiedzi i walidacji
        var infoPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 8, 0, 4)
        };
        infoPanel.SuspendLayout();
        _hintLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = _palette.TextSecondary
        };
        _validationLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = _palette.DangerFg,
            Margin = new Padding(0, 4, 0, 0)
        };
        infoPanel.Controls.Add(_hintLabel, 0, 0);
        infoPanel.Controls.Add(_validationLabel, 0, 1);
        _rootLayout.Controls.Add(infoPanel, 0, 2);

        // Przyciski dolne
        var buttonsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 6, 0, 0)
        };
        buttonsPanel.SuspendLayout();
        _applyButton = new Button
        {
            Text = isEditMode ? _strings.BtnSaveChanges : _strings.BtnAddException,
            AutoSize = true,
            Padding = new Padding(12, 4, 12, 4),
            Margin = new Padding(0)
        };
        _applyButton.Click += OnApplyClick;

        _cancelButton = new Button
        {
            Text = _strings.BtnCancel,
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            Padding = new Padding(12, 4, 12, 4),
            Margin = new Padding(0, 0, 8, 0)
        };

        buttonsPanel.Controls.Add(_applyButton);
        buttonsPanel.Controls.Add(_cancelButton);
        _rootLayout.Controls.Add(buttonsPanel, 0, 3);

        AcceptButton = _applyButton;
        CancelButton = _cancelButton;

        LoadInitialState(requestEntry, existingOverride, preExistingFlags, initialTargetName);
        UpdatePreviewAndValidation();
        ApplyWrapConstraints(ClientSize.Width);

        buttonsPanel.ResumeLayout(performLayout: false);
        infoPanel.ResumeLayout(performLayout: false);
        _flagsFlow.ResumeLayout(performLayout: false);
        configGrid.ResumeLayout(performLayout: false);
        configGroup.ResumeLayout(performLayout: false);
        searchRow.ResumeLayout(performLayout: false);
        pickerLayout.ResumeLayout(performLayout: false);
        _pickerGroup.ResumeLayout(performLayout: false);
        _rootLayout.ResumeLayout(performLayout: false);
        _scrollHost.ResumeLayout(performLayout: false);
        ResumeLayout(performLayout: false);
        _initializing = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeHelper.ApplyTitleBarTheme(this, _palette.IsDark);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyLayoutForWorkArea(GetActiveWorkingArea(e.SuggestedRectangle));
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        RefreshLayoutIfScreenChanged();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        if (_applyingLayout
            || _initializing
            || !IsHandleCreated
            || !Visible
            || IsDisposed
            || _disposed)
        {
            return;
        }

        Rectangle workArea = GetActiveWorkingArea();
        if (workArea != _lastAppliedWorkArea || DeviceDpi != _lastAppliedDpi)
        {
            ApplyLayoutForWorkArea(workArea);
        }
        else
        {
            EnsureLocationWithinWorkingArea(workArea);
        }
    }

    private void RefreshLayoutIfScreenChanged()
    {
        if (_applyingLayout
            || _initializing
            || !IsHandleCreated
            || !Visible
            || IsDisposed
            || _disposed)
        {
            return;
        }

        Rectangle workArea = GetActiveWorkingArea();
        if (workArea == _lastAppliedWorkArea && DeviceDpi == _lastAppliedDpi)
        {
            return;
        }

        ApplyLayoutForWorkArea(workArea);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateWrappingAndEditHeight();
        if (!_isEditMode)
        {
            _ = ReloadRunningAppsAsync();
        }
    }

    protected override void Dispose(bool disposing)
    {
        bool firstDispose = disposing && !_disposed;
        if (firstDispose)
        {
            _disposed = true;
            _filterDebounceTimer.Stop();
            _filterDebounceTimer.Dispose();
            _lifetimeCts.Cancel();
            _lifetimeCts.Dispose();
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

    private Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 0, 10, 0),
        ForeColor = _palette.TextSecondary
    };

    private void LoadInitialState(
        PowerRequestEntry? requestEntry,
        PowerOverrideEntry? existingOverride,
        OverrideRequestFlags preExistingFlags,
        string? initialTargetName)
    {
        if (existingOverride is not null)
        {
            _callerTypeCombo.SelectedItem = ToComboString(existingOverride.CallerType);
            _targetNameBox.Text = existingOverride.Name;
            ApplyFlagsToCheckboxes(existingOverride.Flags);
            _hintLabel.Text = BuildFooterHint(null);
            return;
        }

        if (requestEntry is not null)
        {
            _callerTypeCombo.SelectedItem = ToComboString(requestEntry.CallerType);
            _targetNameBox.Text = !string.IsNullOrWhiteSpace(initialTargetName)
                ? initialTargetName
                : requestEntry.OverrideName;

            var combinedFlags = preExistingFlags | requestEntry.ToOverrideFlag();
            if (combinedFlags == OverrideRequestFlags.None)
            {
                combinedFlags = OverrideRequestFlags.System;
            }

            ApplyFlagsToCheckboxes(combinedFlags);
            _flagsLoadedFromExistingOverride = preExistingFlags != OverrideRequestFlags.None;
            _hintLabel.Text = BuildFooterHint(requestEntry);
            return;
        }

        _callerTypeCombo.SelectedItem = "PROCESS";
        _systemCheck.Checked = true;
        _hintLabel.Text = BuildFooterHint(null);
    }

    private string BuildFooterHint(PowerRequestEntry? requestEntry)
    {
        var parts = new List<string>(3);
        if (_isEditMode)
        {
            parts.Add(_strings.EditModeHint);
        }

        if (requestEntry is not null && !requestEntry.IsDirectlyOverridable)
        {
            parts.Add(_strings.NonOverridableCategoryWarning(FormatCategory(requestEntry.Category)));
        }

        if (!_isAdmin)
        {
            parts.Add(_strings.UacPromptNote);
        }

        return parts.Count > 0
            ? string.Join(" ", parts)
            : _strings.DefaultPickerHint;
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

    private void ApplyFlagsToCheckboxes(OverrideRequestFlags flags)
    {
        _displayCheck.Checked = flags.HasFlag(OverrideRequestFlags.Display);
        _systemCheck.Checked = flags.HasFlag(OverrideRequestFlags.System);
        _awayModeCheck.Checked = flags.HasFlag(OverrideRequestFlags.AwayMode);
    }

    private async Task ReloadRunningAppsAsync()
    {
        if (_isEditMode || _loadingApps || IsShuttingDown)
        {
            return;
        }

        _loadingApps = true;
        _refreshAppsButton.Enabled = false;
        try
        {
            var apps = await Task.Run(RunningProcessProvider.GetRunningApps, _lifetimeToken);
            if (!IsShuttingDown)
            {
                _allRunningApps = apps;
                _filterDebounceTimer.Stop();
                PopulateAppsList();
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
            _loadingApps = false;
            if (!IsDisposed)
            {
                _refreshAppsButton.Enabled = true;
            }
        }
    }

    private void PopulateAppsList()
    {
        var filter = _searchBox.Text.Trim();
        var items = new List<ListViewItem>(_allRunningApps.Count);
        foreach (var app in _allRunningApps)
        {
            if (!string.IsNullOrEmpty(filter) &&
                !app.ExecutableName.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                (app.WindowTitle is null || !app.WindowTitle.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var item = new ListViewItem(app.ExecutableName);
            item.SubItems.Add(app.WindowTitle ?? _strings.BackgroundProcessLabel);
            item.SubItems.Add(app.ProcessCount.ToString());
            item.Tag = app;
            items.Add(item);
        }

        _appsListView.BeginUpdate();
        try
        {
            _appsListView.Items.Clear();
            if (items.Count > 0)
            {
                _appsListView.Items.AddRange(items.ToArray());
            }
        }
        finally
        {
            _appsListView.EndUpdate();
        }
    }

    private void OnAppSelectionChanged(object? sender, EventArgs e)
    {
        if (_appsListView.SelectedItems.Count == 0)
        {
            return;
        }

        if (_appsListView.SelectedItems[0].Tag is RunningAppItem app)
        {
            ApplyProcessSelection(app.ExecutableName);
        }
    }

    private void OnBrowseExeClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = _strings.BrowseExeTitle,
            Filter = _strings.BrowseExeFilter,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            ApplyProcessSelection(Path.GetFileName(dialog.FileName));
        }
    }

    private void OnUseAlternateIdentifierClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_alternateIdentifier))
        {
            return;
        }

        bool isOnAlternate = string.Equals(_targetNameBox.Text.Trim(), _alternateIdentifier, StringComparison.OrdinalIgnoreCase);
        string nextTarget = isOnAlternate && !string.IsNullOrWhiteSpace(_primaryIdentifier)
            ? _primaryIdentifier
            : _alternateIdentifier;

        _updatingSelection = true;
        try
        {
            if (_requestEntry is not null)
            {
                _callerTypeCombo.SelectedItem = ToComboString(_requestEntry.CallerType);
            }

            _targetNameBox.Text = nextTarget;
            var callerType = ParseSelectedCallerType();
            if (_existingOverridesMap.TryGetValue((callerType, nextTarget), out var existingFlags) &&
                existingFlags != OverrideRequestFlags.None)
            {
                ApplyFlagsToCheckboxes(existingFlags | (_requestEntry?.ToOverrideFlag() ?? OverrideRequestFlags.None));
                _flagsLoadedFromExistingOverride = true;
            }
            else if (_flagsLoadedFromExistingOverride)
            {
                var fallback = _requestEntry?.ToOverrideFlag() ?? OverrideRequestFlags.System;
                if (fallback == OverrideRequestFlags.None)
                {
                    fallback = OverrideRequestFlags.System;
                }

                ApplyFlagsToCheckboxes(fallback);
                _flagsLoadedFromExistingOverride = false;
            }
        }
        finally
        {
            _updatingSelection = false;
            UpdatePreviewAndValidation();
        }
    }

    private void ApplyProcessSelection(string executableName)
    {
        _updatingSelection = true;
        try
        {
            _callerTypeCombo.SelectedItem = "PROCESS";
            _targetNameBox.Text = executableName;

            if (_existingOverridesMap.TryGetValue((PowerCallerType.Process, executableName), out var existingFlags) &&
                existingFlags != OverrideRequestFlags.None)
            {
                ApplyFlagsToCheckboxes(existingFlags);
                _flagsLoadedFromExistingOverride = true;
            }
            else if (_flagsLoadedFromExistingOverride)
            {
                ApplyFlagsToCheckboxes(OverrideRequestFlags.System);
                _flagsLoadedFromExistingOverride = false;
            }
        }
        finally
        {
            _updatingSelection = false;
            UpdatePreviewAndValidation();
        }
    }

    private void OnFlagCheckChanged(object? sender, EventArgs e)
    {
        if (_initializing || _updatingSelection)
        {
            return;
        }

        _flagsLoadedFromExistingOverride = false;
        UpdatePreviewAndValidation();
    }

    private static Dictionary<(PowerCallerType CallerType, string Name), OverrideRequestFlags> BuildExistingOverridesMap(
        IReadOnlyList<PowerOverrideEntry>? existingOverrides)
    {
        var map = new Dictionary<(PowerCallerType CallerType, string Name), OverrideRequestFlags>(OverrideKeyComparer.Instance);
        if (existingOverrides is null)
        {
            return map;
        }

        foreach (var entry in existingOverrides)
        {
            if (string.IsNullOrWhiteSpace(entry.Name) || entry.Flags == OverrideRequestFlags.None)
            {
                continue;
            }

            var key = (entry.CallerType, entry.Name.Trim());
            map[key] = map.TryGetValue(key, out var existing)
                ? existing | entry.Flags
                : entry.Flags;
        }

        return map;
    }

    private sealed class OverrideKeyComparer : IEqualityComparer<(PowerCallerType CallerType, string Name)>
    {
        public static readonly OverrideKeyComparer Instance = new();

        public bool Equals((PowerCallerType CallerType, string Name) x, (PowerCallerType CallerType, string Name) y) =>
            x.CallerType == y.CallerType &&
            string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((PowerCallerType CallerType, string Name) obj) =>
            HashCode.Combine(obj.CallerType, StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name));
    }

    internal static Size ComputeClampedClientSize(
        Size desiredClientSize,
        Size chromeSize,
        Rectangle workArea)
    {
        int maxClientWidth = Math.Max(300, workArea.Width - chromeSize.Width - 24);
        int maxClientHeight = Math.Max(240, workArea.Height - chromeSize.Height - 24);

        return new Size(
            Math.Min(desiredClientSize.Width, maxClientWidth),
            Math.Min(desiredClientSize.Height, maxClientHeight));
    }

    internal static bool ShouldUseOwnerScreen(bool isHandleCreated, bool isVisible, bool hasLiveOwner) =>
        (!isHandleCreated || !isVisible) && hasLiveOwner;

    private Rectangle GetActiveWorkingArea(Rectangle? suggestedBounds = null)
    {
        Screen? screen = suggestedBounds is { Width: > 0, Height: > 0 } rect
            ? Screen.FromRectangle(rect)
            : ShouldUseOwnerScreen(IsHandleCreated, Visible, Owner is not null && !Owner.IsDisposed)
                ? Screen.FromControl(Owner!)
                : IsHandleCreated
                    ? Screen.FromControl(this)
                    : Screen.FromPoint(Cursor.Position);
        return (screen ?? Screen.PrimaryScreen)?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
    }

    private void UpdateWrappingAndEditHeight()
    {
        if (IsDisposed || _disposed)
        {
            return;
        }

        ApplyLayoutForWorkArea(GetActiveWorkingArea());
    }

    private void ApplyLayoutForWorkArea(Rectangle workArea)
    {
        if (_applyingLayout || IsDisposed || _disposed)
        {
            return;
        }

        _applyingLayout = true;
        try
        {
            Size rawChrome = Size - ClientSize;
            Size chromeSize = rawChrome.Width >= 0 && rawChrome.Height >= 0
                ? rawChrome
                : new Size(16, 39);

            if (!_isEditMode)
            {
                _pickerGroup.MinimumSize = new Size(0, LogicalToDeviceUnits(140));
            }

            int targetWidth = ComputeClampedClientSize(
                new Size(LogicalToDeviceUnits(700), LogicalToDeviceUnits(650)),
                chromeSize,
                workArea).Width;

            int minRequiredHeight;
            _rootLayout.SuspendLayout();
            try
            {
                ApplyWrapConstraints(targetWidth);
                _rootLayout.Dock = DockStyle.Top;
                _rootLayout.AutoSize = true;
                _rootLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                _rootLayout.MinimumSize = new Size(targetWidth, 0);
                _rootLayout.MaximumSize = new Size(targetWidth, 0);
                _rootLayout.RowStyles[0].SizeType = _isEditMode ? SizeType.AutoSize : SizeType.Absolute;
                _rootLayout.RowStyles[0].Height = _isEditMode ? 0f : LogicalToDeviceUnits(160);

                minRequiredHeight = _rootLayout.GetPreferredSize(new Size(targetWidth, 0)).Height;
            }
            finally
            {
                _rootLayout.ResumeLayout(performLayout: false);
            }

            int baseDesiredHeight = _isEditMode ? LogicalToDeviceUnits(320) : LogicalToDeviceUnits(650);
            int desiredHeight = Math.Max(baseDesiredHeight, minRequiredHeight + 8);
            Size targetClientSize = ComputeClampedClientSize(
                new Size(targetWidth, desiredHeight),
                chromeSize,
                workArea);

            bool needsScroll = minRequiredHeight > targetClientSize.Height;

            _rootLayout.SuspendLayout();
            try
            {
                if (needsScroll)
                {
                    int scrollViewportWidth = Math.Max(260, targetClientSize.Width - SystemInformation.VerticalScrollBarWidth);
                    ApplyWrapConstraints(scrollViewportWidth);
                    _rootLayout.Dock = DockStyle.Top;
                    _rootLayout.AutoSize = true;
                    _rootLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    _rootLayout.MinimumSize = new Size(scrollViewportWidth, 0);
                    _rootLayout.MaximumSize = new Size(scrollViewportWidth, 0);
                    _rootLayout.RowStyles[0].SizeType = _isEditMode ? SizeType.AutoSize : SizeType.Absolute;
                    _rootLayout.RowStyles[0].Height = _isEditMode ? 0f : LogicalToDeviceUnits(160);
                }
                else
                {
                    _scrollHost.AutoScrollPosition = Point.Empty;
                    ApplyWrapConstraints(targetClientSize.Width);
                    _rootLayout.MinimumSize = Size.Empty;
                    _rootLayout.MaximumSize = Size.Empty;
                    _rootLayout.AutoSize = false;
                    _rootLayout.Dock = DockStyle.Fill;
                    _rootLayout.RowStyles[0].SizeType = _isEditMode ? SizeType.AutoSize : SizeType.Percent;
                    _rootLayout.RowStyles[0].Height = 100f;
                }
            }
            finally
            {
                _rootLayout.ResumeLayout(performLayout: false);
            }

            if (ClientSize != targetClientSize)
            {
                ClientSize = targetClientSize;
            }

            EnsureLocationWithinWorkingArea(workArea);

            _scrollHost.PerformLayout();
            _rootLayout.PerformLayout();
            _lastAppliedWorkArea = workArea;
            _lastAppliedDpi = DeviceDpi;
        }
        finally
        {
            _applyingLayout = false;
        }
    }

    private void EnsureLocationWithinWorkingArea(Rectangle workArea)
    {
        if (!IsHandleCreated
            || !Visible
            || IsDisposed
            || _disposed)
        {
            return;
        }

        Point clampedLocation = WindowPlacement.ClampLocationToWorkingArea(Location, Size, workArea);
        if (Location == clampedLocation)
        {
            return;
        }

        bool previousGuard = _applyingLayout;
        _applyingLayout = true;
        try
        {
            Location = clampedLocation;
        }
        finally
        {
            _applyingLayout = previousGuard;
        }
    }

    private void ApplyWrapConstraints(int viewportWidth)
    {
        int contentWidth = Math.Max(240, viewportWidth - _rootLayout.Padding.Horizontal - LogicalToDeviceUnits(12));
        if (_hintLabel.MaximumSize.Width != contentWidth)
        {
            _hintLabel.MaximumSize = new Size(contentWidth, 0);
        }

        if (_validationLabel.MaximumSize.Width != contentWidth)
        {
            _validationLabel.MaximumSize = new Size(contentWidth, 0);
        }

        int flagsWidth = Math.Max(200, contentWidth - LogicalToDeviceUnits(150));
        if (_flagsFlow.MaximumSize.Width != flagsWidth)
        {
            _flagsFlow.MaximumSize = new Size(flagsWidth, 0);
        }
    }

    private void UpdatePreviewAndValidation()
    {
        var callerType = ParseSelectedCallerType();
        var flags = ReadSelectedFlags();
        var name = _targetNameBox.Text;

        if (PowerCfgCommandBuilder.TryBuildSetOverrideArguments(callerType, name, flags, out var args, out var error))
        {
            _commandPreviewBox.Text = PowerCfgCommandBuilder.FormatCommandForDisplay(args);
            _validationLabel.Text = string.Empty;
            _applyButton.Enabled = true;
            return;
        }

        _commandPreviewBox.Text = string.Empty;
        _validationLabel.Text = _strings.ValidationErrorMessage(error);
        _applyButton.Enabled = false;
        if (!_initializing)
        {
            UpdateWrappingAndEditHeight();
        }
    }

    private void OnApplyClick(object? sender, EventArgs e)
    {
        if (PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
                ParseSelectedCallerType(),
                _targetNameBox.Text,
                ReadSelectedFlags(),
                out var args,
                out var error))
        {
            BuiltArguments = args;
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        _validationLabel.Text = _strings.ValidationErrorMessage(error);
    }

    private PowerCallerType ParseSelectedCallerType() => (_callerTypeCombo.SelectedItem as string) switch
    {
        "SERVICE" => PowerCallerType.Service,
        "DRIVER" => PowerCallerType.Driver,
        _ => PowerCallerType.Process
    };

    private OverrideRequestFlags ReadSelectedFlags()
    {
        var flags = OverrideRequestFlags.None;
        if (_displayCheck.Checked)
        {
            flags |= OverrideRequestFlags.Display;
        }

        if (_systemCheck.Checked)
        {
            flags |= OverrideRequestFlags.System;
        }

        if (_awayModeCheck.Checked)
        {
            flags |= OverrideRequestFlags.AwayMode;
        }

        return flags;
    }

    private static string ToComboString(PowerCallerType callerType) => callerType switch
    {
        PowerCallerType.Service => "SERVICE",
        PowerCallerType.Driver => "DRIVER",
        _ => "PROCESS"
    };
}
