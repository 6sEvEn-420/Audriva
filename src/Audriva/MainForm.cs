using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Media.Audio;

namespace Audriva;

/// <summary>
/// A deliberately simple, native WinForms interface. The original layout and
/// standard Windows controls are retained; theme and audio controls are small
/// additions rather than a redesigned dashboard.
/// </summary>
internal sealed class MainForm : Form
{
    private const string AppTitle = "Audriva";
    private const string ReleasesUrl = "https://github.com/6sEvEn-420/Audriva/releases";
    private const string ThemeRegistryPath = @"Software\Audriva";
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwaColorDefault = unchecked((int)0xFFFFFFFF);
    private const int DwmwcpRound = 2;
    private const int AudioSessionUnavailableRefreshMs = 5000;
    private const int AudioSessionAvailableRefreshMs = 1500;
    private const int HeadsetWarningRefreshMs = 2000;
    private const int CallQualityRow = 2;
    private const string CallQualityWarningText = "Headset microphone in use — Bluetooth audio is in call quality";
    private const int DevModeClickThreshold = 13;
    private const long DevModeClickWindowMs = 650;
    private static readonly TimeSpan ConnectionOpenTimeout = TimeSpan.FromSeconds(12);

    private const int WmSetRedraw = 0x000B;
    private const uint SpiGetClientAreaAnimation = 0x1042;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(
        uint uiAction,
        uint uiParam,
        [MarshalAs(UnmanagedType.Bool)] out bool pvParam,
        uint fWinIni);

    private readonly StudioDeviceListBox _deviceList = new();
    private readonly Label _emptyDevicesLabel = new();
    private readonly StudioButton _connectButton = new();
    private readonly StudioButton _disconnectButton = new();
    private readonly StudioButton _refreshButton = new();
    private readonly PlanetToggle _themeButton = new();
    private readonly StudioButton _phoneMuteButton = new();
    private readonly FlatVolumeSlider _phoneVolumeTrackBar = new();
    private readonly Label _phoneVolumeValueLabel = new();
    private readonly Label _statusLabel = new();
    private readonly StatusIndicatorLabel _audioStatusLabel = new();
    private readonly Label _callQualityLabel = new();
    private readonly LinkLabel _callQualityHelpLink = new();
    private readonly ToolTip _toolTip = new();
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly TrayMenuRenderer _trayMenuRenderer = new();
    private readonly ToolStripMenuItem _trayConnectItem;
    private readonly ToolStripMenuItem _trayDisconnectItem;
    private readonly ToolStripMenuItem _trayAutoConnectItem;
    private readonly ToolStripMenuItem _trayRememberGainItem;
    private readonly ToolStripMenuItem _trayStartupItem;
    private readonly ToolStripSeparator _trayHeadsetSeparator = new() { Visible = false };
    private readonly ToolStripMenuItem _trayHeadsetStatusItem = new("Headset") { Enabled = false, Visible = false };
    private readonly ToolStripMenuItem _trayHeadsetAncMenu = new("Noise Control") { Visible = false };
    private readonly ToolStripMenuItem _trayOpenTuneItem = new("Open Audriva Eclipse") { Visible = false };
    private readonly AudioSessionVolumeController _audioSessionVolume = new();
    private readonly InputGainMemory _inputGainMemory = new();
    private readonly System.Windows.Forms.Timer _audioSessionTimer = new() { Interval = AudioSessionUnavailableRefreshMs };
    private readonly System.Windows.Forms.Timer _headsetWarningTimer = new() { Interval = HeadsetWarningRefreshMs };
    private readonly System.Windows.Forms.Timer _themeTransitionTimer = new() { Interval = 16 };
    private readonly Stopwatch _themeTransitionClock = new();
    private const double ThemeTransitionDurationMs = 220;
    private ThemePalette _currentPalette;
    private ThemePalette _transitionStartPalette;
    private ThemePalette _transitionTargetPalette;
    private double _toggleStartValue;
    private double _toggleTargetValue;
    private double _currentToggleValue;
    private float _currentUniverseOpacity;
    private float _startUniverseOpacity;
    private float _targetUniverseOpacity;
    private int _lastDwmDarkFlag = -1;
    private int _lastCaptionColorRef = int.MinValue;
    private int _lastTextColorRef = int.MinValue;
    private int _lastBorderColorRef = int.MinValue;
    private ConstellationHeaderPanel? _headerPanel;
    private UniverseBodyPanel? _bodyPanel;
    private CelestialEventController? _events;
    private SeamFreeGroupBox? _deviceGroup;
    private BufferedFlowLayoutPanel? _buttonsPanel;
    private BufferedTableLayoutPanel? _lowerPanel;
    private BufferedFlowLayoutPanel? _volumePanel;
    private Label? _volumeTitle;
    private BufferedLinkLabel? _settingsButton;
    private BufferedTableLayoutPanel? _callQualityRow;
    private ThemeCrossfadeOverlay? _crossfadeOverlay;
    private bool _initialSizeApplied;
    private string? _lastDeviceId;
    private bool _autoConnectEnabled;
    private bool _rememberInputGain;
    private bool _activeDeviceGainRestored;
    private bool _initialAutoConnectDone;
    private readonly bool _startHidden;
    private bool _startHiddenApplied;

    // Hidden Dev Mode: click Scan 13 times rapidly.
    // Confirmed only by the mascot peek animation; there is no text or popup.
    private readonly Stopwatch _devClickClock = new();
    private int _devClickCount;
    private bool _devMode;

    private DeviceWatcher? _watcher;
    private TypedEventHandler<DeviceWatcher, DeviceInformation>? _watcherAddedHandler;
    private TypedEventHandler<DeviceWatcher, DeviceInformationUpdate>? _watcherRemovedHandler;
    private TypedEventHandler<DeviceWatcher, DeviceInformationUpdate>? _watcherUpdatedHandler;
    private TypedEventHandler<DeviceWatcher, object>? _watcherEnumerationCompletedHandler;
    private TypedEventHandler<DeviceWatcher, object>? _watcherStoppedHandler;
    private AudioPlaybackConnection? _activeConnection;
    private string? _activeDeviceId;
    private string? _activeDeviceName;
    private string? _connectionAttemptDeviceId;
    private int _watcherGeneration;
    private int _openedStateSeen;
    private TaskCompletionSource<bool>? _openedSignal;
    private bool _connecting;
    private bool _isLive;
    private bool _allowExit;
    private bool _isExiting;
    private bool _darkMode;
    private bool _audioSessionAvailable;
    private bool _headsetCallQualityActive;
    private string? _headsetCallQualityApp;
    private bool _headsetCallQualityMultiple;
    private bool _phoneMuted;
    private bool _suppressVolumeEvents;
    private int _lastAppliedGainPercent = -1;
    private string? _lastAudioStatusTip;
    private string? _lastVolumeTip;
    private bool _trayNoticeShown;
    private bool _autoReconnectRunning;
    private CancellationTokenSource? _reconnectCancellation;
    private StatusTone _statusTone = StatusTone.Neutral;
    private Icon? _applicationIcon;
    private readonly Font _bodyFont;
    private readonly Font _semiBoldFont;
    private readonly Font _smallFont;
    private readonly Font _listFont;
    private readonly Font _readoutFont;

    public MainForm(bool startHidden = false)
    {
        _startHidden = startHidden;
        _darkMode = LoadDarkModePreference();
        _lastDeviceId = LoadLastDeviceId();
        _autoConnectEnabled = LoadAutoConnectPreference();
        _rememberInputGain = _inputGainMemory.Enabled;
        _currentPalette = CreateThemePalette(_darkMode);
        _transitionStartPalette = _currentPalette;
        _transitionTargetPalette = _currentPalette;
        _currentUniverseOpacity = _darkMode ? 1f : 0f;
        _startUniverseOpacity = _currentUniverseOpacity;
        _targetUniverseOpacity = _currentUniverseOpacity;
        _toggleStartValue = _darkMode ? 1d : 0d;
        _toggleTargetValue = _toggleStartValue;
        _currentToggleValue = _toggleStartValue;
        _applicationIcon = LoadApplicationIcon();
        _bodyFont = StudioFonts.CreateBody(9F);
        _semiBoldFont = StudioFonts.CreateSemiBold(9F);
        _smallFont = StudioFonts.CreateSmall(8.5F);
        _listFont = StudioFonts.CreateBody(9.5F);
        _readoutFont = StudioFonts.CreateBody(8.75F);

        Text = AppTitle;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new System.Drawing.Size(560, 430);
        Size = new System.Drawing.Size(660, 500);
        Font = _bodyFont;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        BackColor = SystemColors.Control;
        Icon = (Icon)_applicationIcon.Clone();

        _events = new CelestialEventController(
            CanRunCelestialEvents,
            dirtyRect => _headerPanel?.InvalidateEventRegion(dirtyRect),
            CanRunForcedDevEvent);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        BuildInterface();
        ApplyDpiScale(applyInitialSize: true);

        var showItem = new ToolStripMenuItem("Open", null, (_, _) => RestoreFromTray());
        _trayConnectItem = new ToolStripMenuItem("Connect", null, async (_, _) => await QuickConnectFromTrayAsync());
        _trayDisconnectItem = new ToolStripMenuItem("Disconnect", null, (_, _) => DisconnectByUser());
        _trayAutoConnectItem = new ToolStripMenuItem("Auto-connect on launch", null, (_, _) => ToggleAutoConnect())
        {
            Checked = _autoConnectEnabled
        };
        _trayRememberGainItem = new ToolStripMenuItem("Remember input gain per phone", null, (_, _) => ToggleRememberInputGain())
        {
            Checked = _rememberInputGain
        };
        _trayStartupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartWithWindows())
        {
            Checked = IsStartWithWindowsEnabled()
        };
        var checkUpdatesItem = new ToolStripMenuItem("Check for updates", null, (_, _) => OpenReleasesPage());
        var exitItem = new ToolStripMenuItem("Quit", null, (_, _) => ExitApplication());
        _trayMenu.Items.Add(showItem);
        _trayMenu.Items.Add(_trayConnectItem);
        _trayMenu.Items.Add(_trayDisconnectItem);
        _trayMenu.Items.Add(_trayHeadsetSeparator);
        _trayMenu.Items.Add(_trayHeadsetStatusItem);
        _trayMenu.Items.Add(_trayHeadsetAncMenu);
        _trayMenu.Items.Add(_trayOpenTuneItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_trayAutoConnectItem);
        _trayMenu.Items.Add(_trayRememberGainItem);
        _trayMenu.Items.Add(_trayStartupItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(checkUpdatesItem);
        _trayMenu.Items.Add(exitItem);
        BuildHeadsetAncSubmenu();
        _trayOpenTuneItem.Click += (_, _) => TuneBridgeClient.TryShowWindow();
        _trayMenu.Opening += (_, _) =>
        {
            SyncTrayMenuState();
            SyncHeadsetTrayState();
            _trayRememberGainItem.Checked = _rememberInputGain;
            _trayStartupItem.Checked = IsStartWithWindowsEnabled();
        };

        _trayIcon = new NotifyIcon
        {
            Text = "Audriva — Standby",
            Icon = (Icon)_applicationIcon.Clone(),
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

        _audioSessionTimer.Tick += (_, _) => RefreshPhoneAudioSession();
        _headsetWarningTimer.Tick += (_, _) => RefreshHeadsetCallQuality();
        _themeTransitionTimer.Tick += (_, _) => AdvanceThemeTransition();
        Shown += (_, _) =>
        {
            StartDeviceWatcher();
            _events.SyncLifecycle();
        };
        // Minimize remains a normal taskbar operation. Only the Close button
        // hides the window to the notification area (see OnFormClosing).
        FormClosing += OnFormClosing;

        ApplyTheme(_currentPalette, transitionComplete: true);
        SetStatus("Scanning audio devices…");
        SetAudioStatus("Standby");
        UpdateControls();
    }

    private static bool AnimationsAllowed()
    {
        if (SystemInformation.HighContrast || !SystemInformation.UIEffectsEnabled)
            return false;
        return !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out bool enabled, 0) || enabled;
    }

    private bool CanRunCelestialEvents() =>
        !_isExiting &&
        !IsDisposed &&
        !Disposing &&
        Visible &&
        WindowState != FormWindowState.Minimized &&
        _darkMode &&
        _currentUniverseOpacity >= 0.99f &&
        AnimationsAllowed();

    private bool CanRunForcedDevEvent() =>
        !_isExiting &&
        !IsDisposed &&
        !Disposing &&
        Visible &&
        WindowState != FormWindowState.Minimized;

    private void OnRefreshButtonClicked()
    {
        RegisterDevModeClick();
        RestartDeviceWatcher();
    }

    private void RegisterDevModeClick()
    {
        long elapsed = _devClickClock.ElapsedMilliseconds;
        if (!_devClickClock.IsRunning || elapsed > DevModeClickWindowMs)
            _devClickCount = 1;
        else
            _devClickCount++;

        _devClickClock.Restart();

        if (_devClickCount >= DevModeClickThreshold)
        {
            _devClickCount = 0;
            _devMode = !_devMode;
            if (_devMode)
            {
                // Silent confirmation: play the mascot peek, nothing else.
                _events?.TriggerPreview(CelestialEventKind.AlienPeek, forceVisible: true);
            }
            else
            {
                _events?.CancelActiveEvent();
                _events?.SyncLifecycle();
            }
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode == Keys.F5 || (e.Control && e.KeyCode == Keys.R))
        {
            if (!_connecting)
            {
                RestartDeviceWatcher();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            return;
        }

        if (e.Control && e.KeyCode == Keys.M)
        {
            if (_activeConnection is not null && _audioSessionAvailable)
            {
                TogglePhoneMute();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            return;
        }

        if (e.Control && e.KeyCode == Keys.T)
        {
            ToggleTheme();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (!_devMode)
            return;

        switch (e.KeyCode)
        {
            case Keys.D1:
            case Keys.NumPad1:
                _events?.TriggerPreview(CelestialEventKind.ShootingStar, forceVisible: true);
                e.Handled = true;
                break;
            case Keys.D2:
            case Keys.NumPad2:
                _events?.TriggerPreview(CelestialEventKind.MeteorShower, forceVisible: true);
                e.Handled = true;
                break;
            case Keys.D3:
            case Keys.NumPad3:
                _events?.TriggerPreview(CelestialEventKind.UfoFlyby, forceVisible: true);
                e.Handled = true;
                break;
            case Keys.D4:
            case Keys.NumPad4:
                _events?.TriggerPreview(CelestialEventKind.AlienPeek, forceVisible: true);
                e.Handled = true;
                break;
            case Keys.Escape:
                _events?.CancelActiveEvent();
                e.Handled = true;
                break;
        }
    }

    private int GetSkyBandHeight()
    {
        float scale = DeviceDpi / 96f;
        int minBand = _headerPanel is not null ? _headerPanel.Height : (int)Math.Round(116 * scale);
        int targetBand = (int)Math.Round(ClientSize.Height * ConstellationHeaderRenderer.SkyHeightFraction);
        return Math.Max(minBand, Math.Max(targetBand, (int)Math.Round(176 * scale)));
    }

    /// <summary>
    /// Stops visual timers, pauses the audio-session poll and frees the cached
    /// deep-universe bitmap only while hidden in the notification area, so the
    /// window uses nothing while it sits in the tray.
    /// </summary>
    private void PauseAllWorkForTray()
    {
        _events?.SuspendImmediately();
        _audioStatusLabel.IsPulsing = false;
        _audioSessionTimer.Stop();
        _headsetWarningTimer.Stop();

        if (_themeTransitionTimer.Enabled)
        {
            _themeTransitionTimer.Stop();
            _themeTransitionClock.Stop();
            _crossfadeOverlay?.EndAndDispose();
            if (_headerPanel is not null) _headerPanel.Visible = true;
            if (_bodyPanel is not null) _bodyPanel.Visible = true;
            _currentUniverseOpacity = _targetUniverseOpacity;
            _currentToggleValue = _toggleTargetValue;
            _themeButton.SetValue(_toggleTargetValue);
            ApplyTheme(_transitionTargetPalette, transitionComplete: true);
        }

        ConstellationHeaderRenderer.ReleaseCache();
        _events?.ReleaseSprites();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            PauseAllWorkForTray();
            return;
        }

        _events?.SyncLifecycle();
        if (_isLive && _activeConnection is not null && !_audioSessionTimer.Enabled)
        {
            RefreshPhoneAudioSession();
            _audioSessionTimer.Start();
            UpdateControls();
        }
        UpdateHeadsetWarningTimerState();
        ApplyAudioStatusColor();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // Freeze celestial animations and rarity cooldown immediately while minimized
        // to the taskbar (without releasing cached sky bitmap unless hidden to tray).
        _events?.SyncLifecycle();
        UpdateHeadsetWarningTimerState();
        ApplyAudioStatusColor();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplyDpiScale(applyInitialSize: !_initialSizeApplied);
        _initialSizeApplied = true;
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyDpiScale(applyInitialSize: false);
        _headerPanel?.Invalidate(true);
        _bodyPanel?.Invalidate(true);
    }

    private void ApplyDpiScale(bool applyInitialSize)
    {
        float scale = DeviceDpi / 96f;
        int S(float px) => (int)Math.Round(px * scale);

        MinimumSize = new System.Drawing.Size(S(560), S(430));
        if (applyInitialSize)
            Size = new System.Drawing.Size(S(660), S(500));

        if (_headerPanel is not null)
            _headerPanel.Height = S(116);

        if (_bodyPanel is not null)
        {
            _bodyPanel.Padding = new Padding(S(22), 0, S(22), S(22));
            _bodyPanel.RowStyles[1].Height = S(54);
            _bodyPanel.RowStyles[CallQualityRow].Height = _headsetCallQualityActive ? S(28) : 0;
            _bodyPanel.RowStyles[3].Height = S(38);
            _bodyPanel.RowStyles[4].Height = S(52);
        }

        if (_deviceGroup is not null)
            _deviceGroup.Padding = new Padding(S(8), S(10), S(8), S(8));

        _deviceList.UpdateRowHeightForDpi();

        if (_buttonsPanel is not null)
            _buttonsPanel.Padding = new Padding(0, S(10), 0, 0);

        _connectButton.Size = new System.Drawing.Size(S(106), S(34));
        _connectButton.Margin = new Padding(0, 0, S(8), 0);
        _disconnectButton.Size = new System.Drawing.Size(S(104), S(34));
        _disconnectButton.Margin = new Padding(0, 0, S(8), 0);
        _refreshButton.Size = new System.Drawing.Size(S(88), S(34));
        _refreshButton.Margin = new Padding(0, 0, 0, 0);

        if (_volumePanel is not null)
            _volumePanel.Padding = new Padding(0, S(7), 0, 0);

        if (_volumeTitle is not null)
        {
            _volumeTitle.Size = new System.Drawing.Size(S(74), S(30));
            _volumeTitle.Margin = new Padding(0, 0, S(6), 0);
        }

        _phoneVolumeTrackBar.Size = new System.Drawing.Size(S(126), S(30));
        _phoneVolumeTrackBar.Margin = new Padding(0, 0, S(4), 0);
        _phoneVolumeValueLabel.Size = new System.Drawing.Size(S(40), S(30));
        _phoneMuteButton.Size = new System.Drawing.Size(S(64), S(30));
        _phoneMuteButton.Margin = new Padding(S(4), 0, 0, 0);

        if (_settingsButton is not null)
            _settingsButton.Margin = new Padding(S(12), S(14), 0, 0);
    }

    private void BuildInterface()
    {
        _themeButton.AccessibleName = _darkMode ? "Switch to light mode" : "Switch to dark mode";
        _themeButton.Click += (_, _) => ToggleTheme();

        _headerPanel = new ConstellationHeaderPanel(
            background: _currentPalette.Background,
            foreground: _currentPalette.Foreground,
            muted: _currentPalette.Muted,
            existingToggle: _themeButton,
            bandHeightProvider: GetSkyBandHeight,
            events: _events)
        {
            Dock = DockStyle.Top,
            Height = 116
        };

        var root = new UniverseBodyPanel(
            initialBackground: _currentPalette.Background,
            sliceTopProvider: () => _headerPanel.Height,
            bandHeightProvider: GetSkyBandHeight,
            toggleBoundsProvider: () => _headerPanel.ToggleBounds,
            titleBoundsProvider: g => _headerPanel.LastTitleBounds.IsEmpty
                ? _headerPanel.GetTitleBounds(g)
                : _headerPanel.LastTitleBounds)
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(22, 0, 22, 22),
            AutoSize = false
        };
        _bodyPanel = root;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        var deviceGroup = new SeamFreeGroupBox
        {
            Text = "Audio devices",
            Font = _smallFont,
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 10, 8, 8),
            BackColor = Color.Transparent
        };
        _deviceGroup = deviceGroup;
        _deviceList.Dock = DockStyle.Fill;
        _deviceList.Font = _listFont;
        _deviceList.IntegralHeight = false;
        _deviceList.AccessibleName = "Audio devices";
        _deviceList.SelectedIndexChanged += (_, _) => UpdateControls();
        _deviceList.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && _deviceList.SelectedItem is not null && !_autoReconnectRunning)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                await ConnectSelectedAsync();
            }
        };
        _deviceList.MouseDoubleClick += async (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;

            // A double-click in the blank area must never trigger a connection.
            var hitIndex = _deviceList.IndexFromPoint(e.Location);
            if (hitIndex == ListBox.NoMatches)
                return;

            _deviceList.SelectedIndex = hitIndex;
            await ConnectSelectedAsync();
        };
        _emptyDevicesLabel.Dock = DockStyle.Fill;
        _emptyDevicesLabel.Font = _bodyFont;
        _emptyDevicesLabel.Text = "No devices detected";
        _emptyDevicesLabel.TextAlign = ContentAlignment.MiddleCenter;
        _emptyDevicesLabel.Visible = true;
        deviceGroup.Controls.Add(_deviceList);
        deviceGroup.Controls.Add(_emptyDevicesLabel);
        _emptyDevicesLabel.BringToFront();
        root.Controls.Add(deviceGroup, 0, 0);

        var buttons = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };
        _buttonsPanel = buttons;
        ConfigureButton(_connectButton, "Connect", 106, isPrimary: true);
        _connectButton.Click += async (_, _) =>
        {
            if (_autoReconnectRunning)
                CancelAutoReconnect();
            else
                await ConnectSelectedAsync();
        };
        ConfigureButton(_disconnectButton, "Disconnect", 104);
        _disconnectButton.Click += (_, _) => DisconnectByUser();
        ConfigureButton(_refreshButton, "Scan", 88);
        _refreshButton.Click += (_, _) => OnRefreshButtonClicked();
        buttons.Controls.AddRange([_connectButton, _disconnectButton, _refreshButton]);
        root.Controls.Add(buttons, 0, 1);

        var callQualityRow = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Visible = false
        };
        _callQualityRow = callQualityRow;
        callQualityRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        callQualityRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _callQualityLabel.Dock = DockStyle.Fill;
        _callQualityLabel.Font = _smallFont;
        _callQualityLabel.TextAlign = ContentAlignment.MiddleLeft;
        _callQualityLabel.AutoEllipsis = true;
        _callQualityLabel.Margin = new Padding(0, 0, 8, 0);
        _callQualityLabel.Text = CallQualityWarningText;
        _callQualityLabel.AccessibleName = "Audio quality warning";
        _callQualityLabel.AccessibleRole = AccessibleRole.Alert;
        _callQualityLabel.AccessibleDescription = CallQualityWarningText;
        _callQualityHelpLink.Text = "How to fix";
        _callQualityHelpLink.Font = _smallFont;
        _callQualityHelpLink.AutoSize = true;
        _callQualityHelpLink.Anchor = AnchorStyles.Right;
        _callQualityHelpLink.Margin = Padding.Empty;
        _callQualityHelpLink.AccessibleName = "How to fix Bluetooth call-quality audio";
        _callQualityHelpLink.AccessibleDescription = "Opens the steps to release the headset microphone and restore stereo sound.";
        _callQualityHelpLink.LinkClicked += (_, _) => ShowCallQualityHelp();
        callQualityRow.Controls.Add(_callQualityLabel, 0, 0);
        callQualityRow.Controls.Add(_callQualityHelpLink, 1, 0);
        root.Controls.Add(callQualityRow, 0, CallQualityRow);

        var statusRow = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.Font = _semiBoldFont;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.AutoEllipsis = true;
        _statusLabel.AccessibleName = "Connection status";
        _audioStatusLabel.Dock = DockStyle.Fill;
        _audioStatusLabel.Font = _bodyFont;
        _audioStatusLabel.AccessibleName = "Audio status";
        _statusLabel.Text = "Scanning audio devices…";
        _audioStatusLabel.Text = "Standby";
        statusRow.Controls.Add(_statusLabel, 0, 0);
        statusRow.Controls.Add(_audioStatusLabel, 1, 0);
        root.Controls.Add(statusRow, 0, 3);

        var lower = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 1, 0, 0),
            Margin = Padding.Empty
        };
        _lowerPanel = lower;
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var volumePanel = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 7, 0, 0),
            Margin = Padding.Empty
        };
        _volumePanel = volumePanel;
        var volumeTitle = new Label
        {
            Text = "Input gain",
            Font = _bodyFont,
            Width = 74,
            Height = 30,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 6, 0)
        };
        _volumeTitle = volumeTitle;
        volumePanel.Controls.Add(volumeTitle);

        _phoneVolumeTrackBar.Minimum = 0;
        _phoneVolumeTrackBar.Maximum = 100;
        _phoneVolumeTrackBar.Value = 100;
        _phoneVolumeTrackBar.Width = 126;
        _phoneVolumeTrackBar.Height = 30;
        _phoneVolumeTrackBar.SmallChange = 1;
        _phoneVolumeTrackBar.LargeChange = 10;
        _phoneVolumeTrackBar.Margin = new Padding(0, 0, 4, 0);
        _phoneVolumeTrackBar.Enabled = false;
        _phoneVolumeTrackBar.AccessibleName = "Input gain";
        _phoneVolumeTrackBar.AccessibleDescription =
            "Adjusts the phone's incoming audio level from 0 to 100 percent. Changes only the phone audio stream.";
        _phoneVolumeTrackBar.ValueChanged += (_, _) => OnPhoneVolumeChanged();
        volumePanel.Controls.Add(_phoneVolumeTrackBar);

        _phoneVolumeValueLabel.Text = "—";
        _phoneVolumeValueLabel.Font = _readoutFont;
        _phoneVolumeValueLabel.Width = 40;
        _phoneVolumeValueLabel.Height = 30;
        _phoneVolumeValueLabel.TextAlign = ContentAlignment.MiddleCenter;
        _phoneVolumeValueLabel.Margin = new Padding(0);
        volumePanel.Controls.Add(_phoneVolumeValueLabel);

        ConfigureButton(_phoneMuteButton, "Mute", 64);
        _phoneMuteButton.Height = 30;
        _phoneMuteButton.Margin = new Padding(4, 0, 0, 0);
        _phoneMuteButton.Enabled = false;
        _phoneMuteButton.Click += (_, _) => TogglePhoneMute();
        UpdateMuteButtonState();
        volumePanel.Controls.Add(_phoneMuteButton);
        lower.Controls.Add(volumePanel, 0, 0);

        var settingsButton = new BufferedLinkLabel
        {
            Text = "Audio settings",
            Font = _bodyFont,
            LinkBehavior = LinkBehavior.HoverUnderline,
            AutoSize = true,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Margin = new Padding(12, 14, 0, 0)
        };
        _settingsButton = settingsButton;
        settingsButton.LinkClicked += (_, _) => OpenSoundSettings();
        lower.Controls.Add(settingsButton, 1, 0);
        root.Controls.Add(lower, 0, 4);

        _toolTip.SetToolTip(_themeButton, _darkMode ? "Switch to light mode" : "Switch to dark mode");
        _toolTip.SetToolTip(_phoneVolumeTrackBar,
            "Controls only the phone's incoming audio stream. Disabled until Windows lists an A2DP audio stream for the phone. Never changes system volume or other apps.");
        _toolTip.SetToolTip(_phoneMuteButton, "Mute or unmute the phone audio stream without changing system volume or other apps.");
        _toolTip.SetToolTip(_callQualityHelpLink, "Show the steps to release the headset microphone and restore full stereo sound.");

        _crossfadeOverlay = new ThemeCrossfadeOverlay();

        // Dock z-order: Fill must be added BEFORE Top so Top sits flush at Y = 0.
        Controls.Add(root);
        Controls.Add(_headerPanel);
        Controls.Add(_crossfadeOverlay);
    }

    private void ConfigureButton(Button button, string text, int width, bool isPrimary = false)
    {
        button.Text = text;
        button.Font = isPrimary ? _semiBoldFont : _bodyFont;
        button.Width = width;
        button.Height = 34;
        button.Margin = new Padding(0, 0, 8, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
    }

    internal static Icon LoadApplicationIcon()
    {
        try
        {
            var executablePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(executablePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(executablePath);
                if (extracted is not null)
                    return extracted;
            }
        }
        catch (Exception) { /* Fall back to the standard Windows icon if extraction fails. */ }

        return (Icon)SystemIcons.Application.Clone();
    }

    private static bool LoadDarkModePreference()
    {
        try
        {
            var value = Registry.GetValue($@"HKEY_CURRENT_USER\{ThemeRegistryPath}", "DarkMode", 0);
            return value is int setting && setting == 1;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void SaveDarkModePreference(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ThemeRegistryPath, writable: true);
            key?.SetValue("DarkMode", enabled ? 1 : 0, RegistryValueKind.DWord);
        }
        catch (Exception)
        {
            // Theme persistence is optional; a registry issue must not affect audio bridging.
        }
    }

    private static string? LoadLastDeviceId()
    {
        try
        {
            return Registry.GetValue($@"HKEY_CURRENT_USER\{ThemeRegistryPath}", "LastDeviceId", null) as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void SaveLastDeviceId(string deviceId)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ThemeRegistryPath, writable: true);
            key?.SetValue("LastDeviceId", deviceId, RegistryValueKind.String);
        }
        catch (Exception)
        {
            // Last-device recall is optional; a registry issue must not affect audio bridging.
        }
    }

    private static bool LoadAutoConnectPreference()
    {
        try
        {
            var value = Registry.GetValue($@"HKEY_CURRENT_USER\{ThemeRegistryPath}", "AutoConnect", 0);
            return value is int setting && setting == 1;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void SaveAutoConnectPreference(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ThemeRegistryPath, writable: true);
            key?.SetValue("AutoConnect", enabled ? 1 : 0, RegistryValueKind.DWord);
        }
        catch (Exception)
        {
            // Auto-connect persistence is optional; a registry issue must not affect audio bridging.
        }
    }

    private static bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            return key?.GetValue(AppTitle) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void ToggleAutoConnect()
    {
        _autoConnectEnabled = !_autoConnectEnabled;
        SaveAutoConnectPreference(_autoConnectEnabled);
        _trayAutoConnectItem.Checked = _autoConnectEnabled;
    }

    private void ToggleRememberInputGain()
    {
        _rememberInputGain = !_rememberInputGain;
        _inputGainMemory.SetEnabled(_rememberInputGain);
        _trayRememberGainItem.Checked = _rememberInputGain;

        if (_rememberInputGain &&
            _activeConnection is not null &&
            _audioSessionAvailable &&
            !string.IsNullOrWhiteSpace(_activeDeviceId))
        {
            // Treat the level already in use as this phone's starting value.
            _activeDeviceGainRestored = true;
            _inputGainMemory.SavePercent(_activeDeviceId, _phoneVolumeTrackBar.Value);
        }
        else
        {
            _activeDeviceGainRestored = false;
        }
    }

    private void ToggleStartWithWindows()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunRegistryPath, writable: true);
            if (key is null)
                return;

            var currentlyEnabled = key.GetValue(AppTitle) is string existing && !string.IsNullOrWhiteSpace(existing);
            if (currentlyEnabled)
            {
                key.DeleteValue(AppTitle, throwOnMissingValue: false);
                _trayStartupItem.Checked = false;
            }
            else
            {
                var executablePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(executablePath))
                    return;
                // Start with Windows opens straight to the tray, without a window.
                key.SetValue(AppTitle, $"\"{executablePath}\" --tray", RegistryValueKind.String);
                _trayStartupItem.Checked = true;
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Could not update startup setting: {FriendlyError(ex)}", StatusTone.Warning);
        }
    }

    private BluetoothSource? GetQuickConnectTarget()
    {
        if (!string.IsNullOrEmpty(_lastDeviceId))
        {
            var lastIndex = FindDeviceIndex(_lastDeviceId);
            if (lastIndex >= 0 && _deviceList.Items[lastIndex] is BluetoothSource last)
                return last;
        }

        if (_deviceList.SelectedItem is BluetoothSource selected)
            return selected;

        return _deviceList.Items.Count > 0 && _deviceList.Items[0] is BluetoothSource first
            ? first
            : null;
    }

    private void SyncTrayMenuState()
    {
        var canQuickConnect = _activeConnection is null && !_connecting && !_autoReconnectRunning;
        var target = canQuickConnect ? GetQuickConnectTarget() : null;
        if (target is not null)
        {
            var name = target.Name.Length > 34 ? target.Name[..33] + "…" : target.Name;
            _trayConnectItem.Text = $"Connect {name}";
            _trayConnectItem.Enabled = true;
            _trayConnectItem.Visible = true;
        }
        else
        {
            _trayConnectItem.Text = "Connect";
            _trayConnectItem.Enabled = false;
            _trayConnectItem.Visible = false;
        }

        _trayDisconnectItem.Enabled = (_activeConnection is not null && !_connecting) || _autoReconnectRunning;
        _trayAutoConnectItem.Checked = _autoConnectEnabled;
        _trayRememberGainItem.Checked = _rememberInputGain;
    }

    private void BuildHeadsetAncSubmenu()
    {
        foreach (var (label, mode, level) in new[]
        {
            ("Off", "Off", "None"),
            ("Transparency", "Transparency", "None"),
            ("ANC · Light", "NoiseCancellation", "Light"),
            ("ANC · Medium", "NoiseCancellation", "Medium"),
            ("ANC · Deep", "NoiseCancellation", "Deep"),
            ("ANC · Smart", "NoiseCancellation", "Smart")
        })
        {
            var item = new ToolStripMenuItem(label) { Tag = (mode, level) };
            item.Click += (_, _) => _ = Task.Run(() => TuneBridgeClient.TrySetAnc(mode, level));
            _trayHeadsetAncMenu.DropDownItems.Add(item);
        }
    }

    private void SyncHeadsetTrayState()
    {
        var status = TuneBridgeClient.TryGetStatus();
        bool show = status is not null && status.Connected;
        _trayHeadsetSeparator.Visible = show;
        _trayHeadsetStatusItem.Visible = show;
        _trayHeadsetAncMenu.Visible = show;
        _trayOpenTuneItem.Visible = status is not null;
        if (!show || status is null)
            return;

        var bat = status.BatteryPercent.HasValue
            ? $" · {status.BatteryPercent}%{(status.Charging ? " ⚡" : status.BatteryPercent <= 20 ? " (Low)" : "")}"
            : string.Empty;
        var deviceName = status.DeviceName ?? string.Empty;
        var name = deviceName.Length > 28 ? deviceName[..27] + "…" : deviceName;
        _trayHeadsetStatusItem.Text = $"Headset: {name}{bat}";

        foreach (ToolStripItem sub in _trayHeadsetAncMenu.DropDownItems)
        {
            if (sub is ToolStripMenuItem mi && mi.Tag is ValueTuple<string, string> tag)
            {
                bool isMatch = string.Equals(status.AncMode, tag.Item1, StringComparison.OrdinalIgnoreCase) &&
                               (tag.Item1 != "NoiseCancellation" || string.Equals(status.AncLevel, tag.Item2, StringComparison.OrdinalIgnoreCase));
                mi.Checked = isMatch;
            }
        }
    }

    private async Task QuickConnectFromTrayAsync()
    {
        if (_connecting || _isExiting || _autoReconnectRunning || _activeConnection is not null)
            return;

        var target = GetQuickConnectTarget();
        if (target is null)
            return;

        var index = FindDeviceIndex(target.Id);
        if (index >= 0)
            _deviceList.SelectedIndex = index;

        await ConnectDeviceAsync(target, isReconnect: false, CancellationToken.None);
    }

    private Bitmap CaptureClientSnapshot(bool excludeToggle)
    {
        int w = Math.Max(1, ClientSize.Width);
        int h = Math.Max(1, ClientSize.Height);
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        // Draw the control tree offscreen so the live screen does not flicker. The
        // toggle icon is excluded so neither snapshot has a ghost icon.
        if (_bodyPanel is not null && _bodyPanel.Width > 0 && _bodyPanel.Height > 0)
        {
            using var bodyBmp = new Bitmap(_bodyPanel.Width, _bodyPanel.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            _bodyPanel.DrawToBitmap(bodyBmp, new Rectangle(0, 0, _bodyPanel.Width, _bodyPanel.Height));
            g.DrawImageUnscaled(bodyBmp, _bodyPanel.Left, _bodyPanel.Top);
        }
        if (_headerPanel is not null && _headerPanel.Width > 0 && _headerPanel.Height > 0)
        {
            bool prevVisible = _themeButton.Visible;
            if (excludeToggle)
                _themeButton.Visible = false;
            try
            {
                using var headBmp = new Bitmap(_headerPanel.Width, _headerPanel.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                _headerPanel.DrawToBitmap(headBmp, new Rectangle(0, 0, _headerPanel.Width, _headerPanel.Height));
                g.DrawImageUnscaled(headBmp, _headerPanel.Left, _headerPanel.Top);
            }
            finally
            {
                if (excludeToggle)
                    _themeButton.Visible = prevVisible;
            }
        }
        return bmp;
    }

    private void ToggleTheme()
    {
        _darkMode = !_darkMode;
        SaveDarkModePreference(_darkMode);

        _themeButton.AccessibleName = _darkMode ? "Switch to light mode" : "Switch to dark mode";
        _toolTip.SetToolTip(_themeButton, _themeButton.AccessibleName);

        // Start from the last rendered colours, planet morph and sky opacity so
        // rapid clicks reverse smoothly without snapping or blocky control flashes.
        _themeTransitionTimer.Stop();
        _transitionStartPalette = _currentPalette;
        _transitionTargetPalette = CreateThemePalette(_darkMode);
        _toggleStartValue = _currentToggleValue;
        _toggleTargetValue = _darkMode ? 1d : 0d;
        _startUniverseOpacity = _currentUniverseOpacity;
        _targetUniverseOpacity = _darkMode ? 1f : 0f;

        if (!AnimationsAllowed())
        {
            _themeTransitionTimer.Stop();
            _themeTransitionClock.Stop();
            if (_crossfadeOverlay is not null && _crossfadeOverlay.IsActive)
            {
                _crossfadeOverlay.EndAndDispose();
                if (_headerPanel is not null) _headerPanel.Visible = true;
                if (_bodyPanel is not null) _bodyPanel.Visible = true;
            }
            _currentUniverseOpacity = _targetUniverseOpacity;
            _currentToggleValue = _toggleTargetValue;
            _themeButton.SetValue(_toggleTargetValue);
            ApplyTheme(_transitionTargetPalette, transitionComplete: true);
            _events?.SyncLifecycle();
            return;
        }

        if (_crossfadeOverlay is not null && IsHandleCreated && Visible && ClientSize.Width > 10 && ClientSize.Height > 10)
        {
            bool wasOverlayActive = _crossfadeOverlay.IsActive;

            // Suppress native Win32 redraws during the snapshot and swap so the
            // GroupBox, TrackBar or Buttons never flash mid-transition.
            SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
            try
            {
                var oldFrame = wasOverlayActive
                    ? _crossfadeOverlay.CaptureCurrentBlendedFrame(ClientSize.Width, ClientSize.Height)
                    : CaptureClientSnapshot(excludeToggle: true);

                _currentUniverseOpacity = _targetUniverseOpacity;
                _themeButton.SetValue(_toggleTargetValue);
                if (_headerPanel is not null) _headerPanel.Visible = true;
                if (_bodyPanel is not null) _bodyPanel.Visible = true;
                ApplyTheme(_transitionTargetPalette, transitionComplete: false, skipTitleBar: true);

                var newFrame = CaptureClientSnapshot(excludeToggle: true);

                if (_headerPanel is not null) _headerPanel.Visible = false;
                if (_bodyPanel is not null) _bodyPanel.Visible = false;

                _crossfadeOverlay.BeginHold(
                    oldFrame,
                    new Rectangle(0, 0, ClientSize.Width, ClientSize.Height),
                    _headerPanel?.ToggleBounds ?? RectangleF.Empty,
                    _toggleStartValue,
                    _darkMode);
                _crossfadeOverlay.SetTargetFrame(newFrame);
                _crossfadeOverlay.BringToFront();
            }
            finally
            {
                SendMessage(Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
            }
            _crossfadeOverlay.Invalidate();
            _crossfadeOverlay.Update();
        }

        _themeTransitionClock.Restart();
        _themeTransitionTimer.Start();
        _events?.SyncLifecycle();
    }

    private void AdvanceThemeTransition()
    {
        if (IsDisposed || Disposing)
        {
            _themeTransitionTimer.Stop();
            _crossfadeOverlay?.EndAndDispose();
            return;
        }

        var progress = Math.Clamp(
            _themeTransitionClock.Elapsed.TotalMilliseconds / ThemeTransitionDurationMs,
            0d, 1d);
        // Smoothstep easing avoids a sudden start or stop.
        var eased = progress * progress * (3d - (2d * progress));
        var finished = progress >= 1d;

        var palette = finished
            ? _transitionTargetPalette
            : InterpolatePalette(_transitionStartPalette, _transitionTargetPalette, eased);
        double toggleValue = finished
            ? _toggleTargetValue
            : _toggleStartValue + ((_toggleTargetValue - _toggleStartValue) * eased);
        _currentToggleValue = toggleValue;

        if (_crossfadeOverlay is not null && _crossfadeOverlay.IsActive)
        {
            _currentPalette = palette;
            _currentUniverseOpacity = finished
                ? _targetUniverseOpacity
                : (float)(_startUniverseOpacity + ((_targetUniverseOpacity - _startUniverseOpacity) * eased));

            // Flip DWM dark-mode glyph color cleanly at the 50% luminance midpoint
            // and keep caption/text smoothly synced without redundant IPC calls.
            ApplyTitleBarTheme(palette, transitionComplete: finished, darkModeFlagOverride: eased >= 0.5d ? _darkMode : !_darkMode);

            if (finished)
            {
                SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
                try
                {
                    _themeButton.SetValue(_toggleTargetValue);
                    if (_headerPanel is not null) _headerPanel.Visible = true;
                    if (_bodyPanel is not null) _bodyPanel.Visible = true;
                    ApplyTheme(_transitionTargetPalette, transitionComplete: true);
                    _crossfadeOverlay.EndAndDispose();
                }
                finally
                {
                    SendMessage(Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
                }
                Invalidate(true);
                Update();
                _themeTransitionTimer.Stop();
                _themeTransitionClock.Stop();
                _events?.SyncLifecycle();
            }
            else
            {
                _crossfadeOverlay.UpdateFrame((float)eased, toggleValue, _darkMode);
            }
            return;
        }

        // Fallback if overlay unavailable.
        _currentUniverseOpacity = finished
            ? _targetUniverseOpacity
            : (float)(_startUniverseOpacity + ((_targetUniverseOpacity - _startUniverseOpacity) * eased));
        _themeButton.SetValue(toggleValue);
        ApplyTheme(palette, transitionComplete: finished);

        if (finished)
        {
            _themeTransitionTimer.Stop();
            _themeTransitionClock.Stop();
            _events?.SyncLifecycle();
        }
    }

    private void ApplyTheme(ThemePalette palette, bool transitionComplete, bool skipTitleBar = false)
    {
        _currentPalette = palette;
        if (BackColor != palette.Background)
            BackColor = palette.Background;
        if (ForeColor != palette.Foreground)
            ForeColor = palette.Foreground;

        var universeOpacity = SystemInformation.HighContrast ? 0f : _currentUniverseOpacity;
        _headerPanel?.UpdateVisualState(palette.Background, palette.Foreground, palette.Muted, universeOpacity);
        _bodyPanel?.UpdateVisualState(palette.Background, universeOpacity);
        if (_lowerPanel is not null)
            _lowerPanel.TopBorderColor = SystemInformation.HighContrast
                ? SystemColors.ControlDarkDark
                : _darkMode
                    ? Color.FromArgb(51, 55, 62)
                    : Color.FromArgb(212, 216, 223);

        foreach (Control control in Controls)
        {
            if (control == _crossfadeOverlay)
                continue;
            if (control == _headerPanel)
            {
                _themeButton.SetPalette(_darkMode, SystemInformation.HighContrast);
                continue;
            }
            ApplyThemeToControl(control, palette);
        }

        _themeButton.AccessibleName = _darkMode ? "Switch to light mode" : "Switch to dark mode";
        _toolTip.SetToolTip(_themeButton, _themeButton.AccessibleName);
        if (transitionComplete)
            _themeButton.SetValue(_darkMode ? 1d : 0d);
        _toolTip.BackColor = palette.Surface;
        _toolTip.ForeColor = palette.Foreground;
        ApplyTrayMenuTheme(palette);
        ApplyStatusTone();
        ApplyAudioStatusColor();
        ApplyVolumeReadoutColor();
        if (!skipTitleBar)
            ApplyTitleBarTheme(palette, transitionComplete);
        if (_crossfadeOverlay is null || !_crossfadeOverlay.IsActive)
            Invalidate(true);
    }

    private void ApplyTrayMenuTheme(ThemePalette palette)
    {
        if (SystemInformation.HighContrast)
        {
            _trayMenu.BackColor = SystemColors.Control;
            _trayMenu.ForeColor = SystemColors.ControlText;
            _trayMenu.Renderer = null;
            ApplyToolStripItemTheme(_trayMenu.Items, palette, themed: false);
            return;
        }

        _trayMenuRenderer.SetPalette(
            background: palette.Surface,
            foreground: palette.Foreground,
            muted: palette.Muted,
            hover: palette.ButtonHover,
            pressed: palette.ButtonBackground,
            border: palette.Border,
            separator: _darkMode ? Color.FromArgb(62, 66, 74) : Color.FromArgb(204, 208, 214));

        _trayMenu.BackColor = palette.Surface;
        _trayMenu.ForeColor = palette.Foreground;
        _trayMenu.Renderer = _trayMenuRenderer;
        ApplyToolStripItemTheme(_trayMenu.Items, palette, themed: true);
    }

    private void ApplyToolStripItemTheme(ToolStripItemCollection items, ThemePalette palette, bool themed)
    {
        foreach (ToolStripItem item in items)
        {
            item.ForeColor = themed ? palette.Foreground : SystemColors.ControlText;
            item.BackColor = themed ? palette.Surface : SystemColors.Control;
            if (item is ToolStripDropDownItem dropDownItem)
            {
                dropDownItem.DropDown.BackColor = themed ? palette.Surface : SystemColors.Control;
                dropDownItem.DropDown.ForeColor = themed ? palette.Foreground : SystemColors.ControlText;
                dropDownItem.DropDown.Renderer = themed ? _trayMenuRenderer : null;
                ApplyToolStripItemTheme(dropDownItem.DropDownItems, palette, themed);
            }
        }
    }

    private static ThemePalette CreateThemePalette(bool darkMode)
    {
        if (SystemInformation.HighContrast)
        {
            return new ThemePalette(
                Background: SystemColors.Control,
                Surface: SystemColors.Control,
                Input: SystemColors.Window,
                Foreground: SystemColors.ControlText,
                Muted: SystemColors.GrayText,
                Border: SystemColors.ControlDarkDark,
                ButtonBackground: SystemColors.Control,
                ButtonHover: SystemColors.Control,
                Link: SystemColors.HotTrack,
                ActiveLink: SystemColors.Highlight,
                NeutralStatus: SystemColors.ControlText,
                SuccessStatus: SystemColors.ControlText,
                WarningStatus: SystemColors.ControlText,
                ErrorStatus: SystemColors.ControlText);
        }

        return new ThemePalette(
            Background: darkMode ? Color.FromArgb(30, 30, 30) : SystemColors.Control,
            Surface: darkMode ? Color.FromArgb(38, 38, 38) : SystemColors.Control,
            Input: darkMode ? Color.FromArgb(26, 26, 26) : SystemColors.Window,
            Foreground: darkMode ? Color.FromArgb(238, 238, 238) : SystemColors.ControlText,
            Muted: darkMode ? Color.FromArgb(170, 170, 170) : SystemColors.GrayText,
            Border: darkMode ? Color.FromArgb(82, 82, 82) : SystemColors.ControlDark,
            ButtonBackground: darkMode ? Color.FromArgb(50, 50, 50) : SystemColors.Control,
            ButtonHover: darkMode ? Color.FromArgb(64, 64, 64) : SystemColors.ControlLight,
            Link: darkMode ? Color.FromArgb(150, 182, 208) : Color.FromArgb(59, 91, 124),
            ActiveLink: darkMode ? Color.FromArgb(184, 210, 230) : Color.FromArgb(36, 62, 92),
            NeutralStatus: darkMode ? Color.FromArgb(225, 225, 225) : SystemColors.ControlText,
            SuccessStatus: darkMode ? Color.FromArgb(196, 210, 224) : Color.FromArgb(37, 42, 50),
            WarningStatus: darkMode ? Color.FromArgb(224, 184, 112) : Color.FromArgb(164, 110, 18),
            ErrorStatus: darkMode ? Color.FromArgb(228, 134, 134) : Color.Firebrick);
    }

    private static ThemePalette InterpolatePalette(ThemePalette from, ThemePalette to, double amount) => new(
        Background: Blend(from.Background, to.Background, amount),
        Surface: Blend(from.Surface, to.Surface, amount),
        Input: Blend(from.Input, to.Input, amount),
        Foreground: Blend(from.Foreground, to.Foreground, amount),
        Muted: Blend(from.Muted, to.Muted, amount),
        Border: Blend(from.Border, to.Border, amount),
        ButtonBackground: Blend(from.ButtonBackground, to.ButtonBackground, amount),
        ButtonHover: Blend(from.ButtonHover, to.ButtonHover, amount),
        Link: Blend(from.Link, to.Link, amount),
        ActiveLink: Blend(from.ActiveLink, to.ActiveLink, amount),
        NeutralStatus: Blend(from.NeutralStatus, to.NeutralStatus, amount),
        SuccessStatus: Blend(from.SuccessStatus, to.SuccessStatus, amount),
        WarningStatus: Blend(from.WarningStatus, to.WarningStatus, amount),
        ErrorStatus: Blend(from.ErrorStatus, to.ErrorStatus, amount));

    private static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0d, 1d);
        static int Channel(int start, int finish, double t) =>
            (int)Math.Round(start + ((finish - start) * t));

        return Color.FromArgb(
            Channel(from.A, to.A, amount),
            Channel(from.R, to.R, amount),
            Channel(from.G, to.G, amount),
            Channel(from.B, to.B, amount));
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_startHidden && !_startHiddenApplied)
        {
            // First show from Windows startup: create the handle, start discovery,
            // and stay hidden in the tray instead of opening the window.
            _startHiddenApplied = true;
            if (!IsHandleCreated)
                CreateHandle();
            StartDeviceWatcher();
            _events?.SyncLifecycle();
            base.SetVisibleCore(false);
            return;
        }

        base.SetVisibleCore(value);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDpiScale(applyInitialSize: !_initialSizeApplied);
        _initialSizeApplied = true;
        ApplyTitleBarTheme(_currentPalette, transitionComplete: !_themeTransitionTimer.Enabled);
    }

    private void ApplyTitleBarTheme(ThemePalette palette, bool transitionComplete, bool? darkModeFlagOverride = null)
    {
        if (!IsHandleCreated || IsDisposed)
            return;

        // DWMWA_USE_IMMERSIVE_DARK_MODE (20) follows the app's theme.
        // During crossfade, switch the title-bar glyph polarity near the 50% midpoint
        // so the caption buttons do not snap at frame 0.
        var highContrast = SystemInformation.HighContrast;
        var effectiveDark = !highContrast && (transitionComplete ? _darkMode : (darkModeFlagOverride ?? _darkMode));
        var enabled = effectiveDark ? 1 : 0;
        var build = Environment.OSVersion.Version.Build;
        try
        {
            var result = 0;
            var dwmFlagChanged = enabled != _lastDwmDarkFlag;
            if (dwmFlagChanged)
            {
                result = DwmSetWindowAttribute(
                    Handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));

                if (result < 0 && build >= 18985 && build < 22000)
                {
                    result = DwmSetWindowAttribute(
                        Handle, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
                }
                _lastDwmDarkFlag = enabled;
            }

            if (build >= 22000)
            {
                // Blend smoothly between light chrome (matching the body) and the abyssal sky top (#05070C).
                var blendedCaption = Blend(SystemColors.Control, ConstellationHeaderRenderer.SkyTopColor, _currentUniverseOpacity);
                var captionColor = highContrast ? DwmwaColorDefault : ToColorRef(blendedCaption);
                var textColor = highContrast ? DwmwaColorDefault : ToColorRef(palette.Foreground);

                if (captionColor != _lastCaptionColorRef)
                {
                    _ = DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
                    _lastCaptionColorRef = captionColor;
                }
                if (textColor != _lastTextColorRef)
                {
                    _ = DwmSetWindowAttribute(Handle, DwmwaTextColor, ref textColor, sizeof(int));
                    _lastTextColorRef = textColor;
                }

                var borderColor = highContrast ? DwmwaColorDefault : ToColorRef(palette.Border);
                if (borderColor != _lastBorderColorRef)
                {
                    _ = DwmSetWindowAttribute(Handle, DwmwaBorderColor, ref borderColor, sizeof(int));
                    _lastBorderColorRef = borderColor;
                }

                var corners = DwmwcpRound;
                _ = DwmSetWindowAttribute(Handle, DwmwaWindowCornerPreference, ref corners, sizeof(int));
            }

            if (dwmFlagChanged && result >= 0 && transitionComplete)
                Invalidate();
        }
        catch (DllNotFoundException) { /* DWM is unavailable only on unsupported Windows environments. */ }
        catch (EntryPointNotFoundException) { /* Older Windows versions may not export this API. */ }
        catch (Exception) { /* Native title-bar theming is best-effort. */ }
    }

    private static int ToColorRef(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    private void ApplyThemeToControl(Control control, ThemePalette palette)
    {
        if (SystemInformation.HighContrast)
        {
            ApplyHighContrastToControl(control);
            return;
        }

        if (control != _deviceGroup)
        {
            if (control.ForeColor != palette.Foreground)
                control.ForeColor = palette.Foreground;
            if (control.BackColor != palette.Background)
                control.BackColor = palette.Background;
        }

        switch (control)
        {
            case SeamFreeGroupBox group:
                group.BackColor = Color.Transparent;
                group.ForeColor = palette.Muted;
                group.BorderColor = _darkMode
                    ? Color.FromArgb(62, 66, 74)
                    : Color.FromArgb(204, 208, 214);
                break;
            case GroupBox:
                control.BackColor = Color.Transparent;
                control.ForeColor = palette.Foreground;
                break;
            case StudioDeviceListBox studioList:
                studioList.ApplyStudioPalette(
                    backColor: palette.Input,
                    foreColor: palette.Foreground,
                    mutedColor: _darkMode ? Color.FromArgb(156, 163, 175) : Color.FromArgb(102, 109, 119),
                    selectionColor: _darkMode ? Color.FromArgb(43, 48, 56) : Color.FromArgb(228, 232, 238),
                    selectionEdge: _darkMode ? Color.FromArgb(122, 134, 152) : Color.FromArgb(74, 85, 104));
                break;
            case ListBox listBox:
                listBox.BackColor = palette.Input;
                listBox.ForeColor = palette.Foreground;
                break;
            case StudioButton studioButton:
                if (studioButton == _connectButton)
                {
                    studioButton.BackColor = _darkMode ? Color.FromArgb(60, 64, 72) : Color.FromArgb(230, 234, 240);
                    studioButton.ForeColor = _darkMode ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 29, 33);
                    studioButton.FlatAppearance.BorderColor = _darkMode ? Color.FromArgb(107, 115, 128) : Color.FromArgb(142, 151, 166);
                    studioButton.FlatAppearance.MouseOverBackColor = _darkMode ? Color.FromArgb(72, 78, 88) : Color.FromArgb(218, 224, 232);
                    studioButton.PressedBackColor = _darkMode ? Color.FromArgb(80, 88, 100) : Color.FromArgb(206, 214, 224);
                }
                else
                {
                    studioButton.BackColor = palette.ButtonBackground;
                    studioButton.ForeColor = palette.Foreground;
                    studioButton.FlatAppearance.BorderColor = palette.Border;
                    studioButton.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
                    studioButton.PressedBackColor = _darkMode ? Color.FromArgb(72, 76, 84) : Color.FromArgb(216, 220, 226);
                }
                studioButton.DisabledBackColor = _darkMode ? Color.FromArgb(40, 42, 46) : Color.FromArgb(236, 237, 240);
                studioButton.DisabledForeColor = _darkMode ? Color.FromArgb(138, 145, 156) : Color.FromArgb(132, 138, 148);
                studioButton.DisabledBorderColor = _darkMode ? Color.FromArgb(60, 63, 70) : Color.FromArgb(196, 200, 206);
                studioButton.Invalidate();
                break;
            case Button button:
                button.BackColor = palette.ButtonBackground;
                button.ForeColor = palette.Foreground;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = palette.Border;
                button.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
                break;
            case LinkLabel callQualityLink when callQualityLink == _callQualityHelpLink:
                callQualityLink.BackColor = palette.Background;
                callQualityLink.LinkColor = palette.WarningStatus;
                callQualityLink.ActiveLinkColor = palette.Foreground;
                callQualityLink.VisitedLinkColor = palette.WarningStatus;
                break;
            case LinkLabel link:
                if (link.LinkColor != palette.Link)
                    link.LinkColor = palette.Link;
                if (link.ActiveLinkColor != palette.ActiveLink)
                    link.ActiveLinkColor = palette.ActiveLink;
                if (link.VisitedLinkColor != link.LinkColor)
                    link.VisitedLinkColor = link.LinkColor;
                if (link.BackColor != palette.Background)
                    link.BackColor = palette.Background;
                break;
            case FlatVolumeSlider slider:
                slider.ApplyTheme(
                    background: palette.Background,
                    track: _darkMode ? Color.FromArgb(58, 62, 70) : Color.FromArgb(208, 212, 218),
                    fill: _darkMode ? Color.FromArgb(203, 213, 225) : Color.FromArgb(71, 85, 105),
                    thumb: _darkMode ? Color.FromArgb(236, 239, 244) : Color.FromArgb(30, 36, 44),
                    disabledTrack: _darkMode ? Color.FromArgb(46, 49, 56) : Color.FromArgb(220, 223, 228),
                    disabledFill: _darkMode ? Color.FromArgb(70, 74, 82) : Color.FromArgb(194, 199, 207),
                    disabledThumb: _darkMode ? Color.FromArgb(98, 103, 112) : Color.FromArgb(174, 180, 189),
                    focusRing: _darkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(100, 116, 139));
                break;
            case StatusIndicatorLabel indicator:
                indicator.BackColor = palette.Background;
                indicator.ForeColor = palette.Foreground;
                break;
            case Label emptyLabel when emptyLabel == _emptyDevicesLabel:
                emptyLabel.BackColor = palette.Input;
                emptyLabel.ForeColor = palette.Muted;
                break;
            case Label statusLabel when statusLabel == _statusLabel:
                statusLabel.BackColor = palette.Background;
                break;
            case Label callQualityLabel when callQualityLabel == _callQualityLabel:
                callQualityLabel.BackColor = palette.Background;
                callQualityLabel.ForeColor = palette.WarningStatus;
                break;
            case Label:
                control.ForeColor = palette.Muted;
                break;
        }

        foreach (Control child in control.Controls)
            ApplyThemeToControl(child, palette);
    }

    private void ApplyHighContrastToControl(Control control)
    {
        if (control != _deviceGroup)
        {
            control.ForeColor = SystemColors.ControlText;
            control.BackColor = SystemColors.Control;
        }

        switch (control)
        {
            case SeamFreeGroupBox group:
                group.BackColor = Color.Transparent;
                group.ForeColor = SystemColors.ControlText;
                group.BorderColor = SystemColors.ControlDarkDark;
                break;
            case GroupBox:
                control.BackColor = Color.Transparent;
                control.ForeColor = SystemColors.ControlText;
                break;
            case StudioDeviceListBox studioList:
                studioList.ApplyStudioPalette(
                    backColor: SystemColors.Window,
                    foreColor: SystemColors.WindowText,
                    mutedColor: SystemColors.WindowText,
                    selectionColor: SystemColors.Highlight,
                    selectionEdge: SystemColors.HighlightText);
                break;
            case ListBox listBox:
                listBox.BackColor = SystemColors.Window;
                listBox.ForeColor = SystemColors.WindowText;
                break;
            case StudioButton studioButton:
                studioButton.BackColor = SystemColors.Control;
                studioButton.ForeColor = SystemColors.ControlText;
                studioButton.FlatAppearance.BorderColor = SystemColors.ControlDarkDark;
                studioButton.FlatAppearance.MouseOverBackColor = SystemColors.Control;
                studioButton.PressedBackColor = SystemColors.Control;
                studioButton.DisabledBackColor = SystemColors.Control;
                studioButton.DisabledForeColor = SystemColors.GrayText;
                studioButton.DisabledBorderColor = SystemColors.ControlDarkDark;
                studioButton.Invalidate();
                break;
            case Button button:
                button.BackColor = SystemColors.Control;
                button.ForeColor = SystemColors.ControlText;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = SystemColors.ControlDarkDark;
                button.FlatAppearance.MouseOverBackColor = SystemColors.Control;
                break;
            case LinkLabel link:
                link.LinkColor = SystemColors.HotTrack;
                link.ActiveLinkColor = SystemColors.Highlight;
                link.VisitedLinkColor = SystemColors.HotTrack;
                link.BackColor = SystemColors.Control;
                break;
            case FlatVolumeSlider slider:
                slider.ApplyTheme(
                    background: SystemColors.Control,
                    track: SystemColors.ControlDarkDark,
                    fill: SystemColors.ControlText,
                    thumb: SystemColors.ControlText,
                    disabledTrack: SystemColors.ControlDark,
                    disabledFill: SystemColors.GrayText,
                    disabledThumb: SystemColors.GrayText,
                    focusRing: SystemColors.ControlText);
                break;
            case StatusIndicatorLabel indicator:
                indicator.BackColor = SystemColors.Control;
                indicator.ForeColor = SystemColors.ControlText;
                break;
            case Label emptyLabel when emptyLabel == _emptyDevicesLabel:
                emptyLabel.BackColor = SystemColors.Window;
                emptyLabel.ForeColor = SystemColors.WindowText;
                break;
            case Label statusLabel when statusLabel == _statusLabel:
                statusLabel.BackColor = SystemColors.Control;
                statusLabel.ForeColor = SystemColors.ControlText;
                break;
            case Label:
                control.ForeColor = SystemColors.ControlText;
                control.BackColor = SystemColors.Control;
                break;
        }

        foreach (Control child in control.Controls)
            ApplyHighContrastToControl(child);
    }

    private void ApplyStatusTone()
    {
        _statusLabel.ForeColor = _statusTone switch
        {
            StatusTone.Success => _currentPalette.SuccessStatus,
            StatusTone.Warning => _currentPalette.WarningStatus,
            StatusTone.Error => _currentPalette.ErrorStatus,
            _ => _currentPalette.NeutralStatus
        };
    }

    private void ApplyAudioStatusColor()
    {
        // Keep the connection text in the normal foreground colour in both themes.
        _audioStatusLabel.ForeColor = _currentPalette.Foreground;
        bool pulsingState = _connecting || _autoReconnectRunning;
        _audioStatusLabel.IsPulsing = Visible && WindowState != FormWindowState.Minimized && !_isExiting && pulsingState && AnimationsAllowed();
        if (SystemInformation.HighContrast)
        {
            _audioStatusLabel.DotColor = pulsingState ? SystemColors.Highlight : SystemColors.ControlText;
        }
        else if (pulsingState)
        {
            _audioStatusLabel.DotColor = _darkMode
                ? Color.FromArgb(224, 184, 112)
                : Color.FromArgb(180, 123, 20);
        }
        else if (_isLive)
        {
            _audioStatusLabel.DotColor = _darkMode
                ? Color.FromArgb(216, 226, 240)
                : Color.FromArgb(37, 42, 50);
        }
        else
        {
            _audioStatusLabel.DotColor = _darkMode
                ? Color.FromArgb(92, 100, 112)
                : Color.FromArgb(154, 161, 172);
        }
    }

    private void ApplyVolumeReadoutColor()
    {
        bool activeUnmuted = _activeConnection is not null && _audioSessionAvailable && !_phoneMuted;
        _phoneVolumeValueLabel.ForeColor = activeUnmuted
            ? _currentPalette.Foreground
            : _currentPalette.Muted;
    }

    private void StartDeviceWatcher()
    {
        if (_isExiting || _watcher is not null)
            return;

        if (Environment.OSVersion.Version.Build < 19041)
        {
            SetStatus("Windows 10 2004 / Windows 11 or newer required.", StatusTone.Error);
            return;
        }

        DeviceWatcher? watcher = null;
        try
        {
            var generation = Interlocked.Increment(ref _watcherGeneration);
            watcher = DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector());
            _watcher = watcher;

            TypedEventHandler<DeviceWatcher, DeviceInformation> addedHandler = (_, info) => PostToUi(() =>
            {
                if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                    return;
                UpsertDevice(info.Id, info.Name);
            });
            TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> removedHandler = (_, update) => PostToUi(() =>
            {
                if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                    return;
                RemoveDevice(update.Id);
            });
            TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> updatedHandler = (sender, update) =>
            {
                _ = RefreshUpdatedDeviceAsync(generation, update.Id);
            };
            TypedEventHandler<DeviceWatcher, object> enumerationCompletedHandler = (_, _) => PostToUi(() =>
            {
                if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                    return;

                _initialAutoConnectDone = true;
                if (_deviceList.Items.Count == 0 && _activeConnection is null)
                    SetStatus("No paired devices found. Pair in Windows Bluetooth settings.");
                else if (_activeConnection is null)
                    SetStatus(FormatDeviceCount(_deviceList.Items.Count));
                UpdateControls();
            });
            TypedEventHandler<DeviceWatcher, object> stoppedHandler = (sender, _) =>
            {
                DeviceWatcherStatus watcherStatus;
                try
                {
                    watcherStatus = sender.Status;
                }
                catch (Exception ex)
                {
                    var error = FriendlyError(ex);
                    PostToUi(() =>
                    {
                        if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                            return;
                        SetStatus($"Scan stopped unexpectedly: {error}", StatusTone.Warning);
                    });
                    return;
                }

                PostToUi(() =>
                {
                    if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                        return;
                    if (watcherStatus == DeviceWatcherStatus.Aborted)
                    {
                        SetStatus("Scan stopped unexpectedly. Press Scan to retry.", StatusTone.Warning);
                    }
                });
            };

            _watcherAddedHandler = addedHandler;
            _watcherRemovedHandler = removedHandler;
            _watcherUpdatedHandler = updatedHandler;
            _watcherEnumerationCompletedHandler = enumerationCompletedHandler;
            _watcherStoppedHandler = stoppedHandler;

            watcher.Added += addedHandler;
            watcher.Removed += removedHandler;
            watcher.Updated += updatedHandler;
            watcher.EnumerationCompleted += enumerationCompletedHandler;
            watcher.Stopped += stoppedHandler;

            SetStatus("Scanning audio devices…");
            watcher.Start();
        }
        catch (Exception ex)
        {
            // If Start or event registration fails part-way through, revoke every
            // subscription and stop the partially initialized watcher.
            if (watcher is not null && ReferenceEquals(_watcher, watcher))
                StopDeviceWatcher();
            else if (watcher is not null)
            {
                try { watcher.Stop(); }
                catch (Exception) { }
            }

            SetStatus($"Bluetooth scan failed: {FriendlyError(ex)}", StatusTone.Error);
        }
    }

    private async Task RefreshUpdatedDeviceAsync(int generation, string deviceId)
    {
        try
        {
            var info = await DeviceInformation.CreateFromIdAsync(deviceId);
            if (info is null)
                return;

            var id = info.Id;
            var name = info.Name;
            PostToUi(() =>
            {
                if (generation != Volatile.Read(ref _watcherGeneration) || _isExiting)
                    return;
                UpsertDevice(id, name);
            });
        }
        catch (Exception)
        {
            // Device metadata can become unavailable while a Bluetooth profile changes.
            // The next Added event or manual Refresh can repopulate the item.
        }
    }

    private void RestartDeviceWatcher()
    {
        StopDeviceWatcher();
        _deviceList.Items.Clear();
        UpdateControls();
        StartDeviceWatcher();
    }

    private void StopDeviceWatcher()
    {
        Interlocked.Increment(ref _watcherGeneration);
        var watcher = _watcher;
        _watcher = null;

        var addedHandler = _watcherAddedHandler;
        var removedHandler = _watcherRemovedHandler;
        var updatedHandler = _watcherUpdatedHandler;
        var completedHandler = _watcherEnumerationCompletedHandler;
        var stoppedHandler = _watcherStoppedHandler;
        _watcherAddedHandler = null;
        _watcherRemovedHandler = null;
        _watcherUpdatedHandler = null;
        _watcherEnumerationCompletedHandler = null;
        _watcherStoppedHandler = null;

        if (watcher is null)
            return;

        // Remove delegates before Stop so late callbacks cannot retain the form.
        try { if (addedHandler is not null) watcher.Added -= addedHandler; }
        catch (Exception) { }
        try { if (removedHandler is not null) watcher.Removed -= removedHandler; }
        catch (Exception) { }
        try { if (updatedHandler is not null) watcher.Updated -= updatedHandler; }
        catch (Exception) { }
        try { if (completedHandler is not null) watcher.EnumerationCompleted -= completedHandler; }
        catch (Exception) { }
        try { if (stoppedHandler is not null) watcher.Stopped -= stoppedHandler; }
        catch (Exception) { }
        try { watcher.Stop(); }
        catch (Exception) { /* Windows may already have stopped the watcher. */ }
    }

    private void UpsertDevice(string id, string? name)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        var safeName = string.IsNullOrWhiteSpace(name) ? "Bluetooth audio device" : name.Trim();
        var selectedId = (_deviceList.SelectedItem as BluetoothSource)?.Id;
        var replacement = new BluetoothSource(id, safeName);
        var existingIndex = FindDeviceIndex(id);

        if (existingIndex >= 0)
            _deviceList.Items[existingIndex] = replacement;
        else
            _deviceList.Items.Add(replacement);

        if (selectedId is not null && selectedId == id)
            _deviceList.SelectedIndex = FindDeviceIndex(id);
        else if (!string.IsNullOrEmpty(_lastDeviceId) && string.Equals(id, _lastDeviceId, StringComparison.Ordinal))
            _deviceList.SelectedIndex = FindDeviceIndex(id);
        else if (_deviceList.SelectedIndex < 0 && _deviceList.Items.Count > 0)
            _deviceList.SelectedIndex = 0;

        if (_activeConnection is null && !_connecting)
            SetStatus(FormatDeviceCount(_deviceList.Items.Count));
        UpdateControls();

        if (_autoConnectEnabled &&
            !_initialAutoConnectDone &&
            !_isExiting &&
            !_connecting &&
            _activeConnection is null &&
            !_autoReconnectRunning &&
            !string.IsNullOrEmpty(_lastDeviceId) &&
            string.Equals(id, _lastDeviceId, StringComparison.Ordinal))
        {
            _initialAutoConnectDone = true;
            PostToUi(() =>
            {
                if (!_isExiting && !_connecting && _activeConnection is null && !_autoReconnectRunning)
                    _ = ConnectDeviceAsync(replacement, isReconnect: false, CancellationToken.None);
            });
        }
    }

    private static string FormatDeviceCount(int count) =>
        count == 1 ? "1 device ready" : $"{count} devices ready";

    private int FindDeviceIndex(string id)
    {
        for (var i = 0; i < _deviceList.Items.Count; i++)
        {
            if (_deviceList.Items[i] is BluetoothSource item && item.Id == id)
                return i;
        }
        return -1;
    }

    private string GetDeviceName(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return "your phone";
        var index = FindDeviceIndex(id);
        return index >= 0 && _deviceList.Items[index] is BluetoothSource source
            ? source.Name
            : "your phone";
    }

    private void RemoveDevice(string id)
    {
        var removedName = GetDeviceName(id);
        var index = FindDeviceIndex(id);
        if (index >= 0)
            _deviceList.Items.RemoveAt(index);

        // A discovery removal can occur briefly during a Bluetooth profile hand-off.
        // The active AudioPlaybackConnection state remains authoritative.
        if (string.Equals(_connectionAttemptDeviceId, id, StringComparison.Ordinal))
        {
            SetStatus("Profile switching; verifying connection…");
        }
        else if (string.Equals(_activeDeviceId, id, StringComparison.Ordinal))
        {
            var state = GetConnectionState(_activeConnection);
            if (state == AudioPlaybackConnectionState.Closed && Volatile.Read(ref _openedStateSeen) == 1)
                HandleUnexpectedDisconnect(id, removedName, "Signal lost.");
            else
                SetStatus("Device unavailable; verifying connection…", StatusTone.Warning);
        }

        if (_deviceList.Items.Count == 0 && _activeConnection is null && !_connecting)
            SetStatus("No devices available.");
        else if (_deviceList.Items.Count > 0 && !_connecting && _activeConnection is null)
            SetStatus(FormatDeviceCount(_deviceList.Items.Count));
        UpdateControls();
    }

    private async Task ConnectSelectedAsync()
    {
        if (_connecting || _isExiting || _autoReconnectRunning)
            return;

        if (_deviceList.SelectedItem is not BluetoothSource selected)
        {
            SetStatus("Select a device first.", StatusTone.Warning);
            return;
        }

        await ConnectDeviceAsync(selected, isReconnect: false, CancellationToken.None);
    }

    private async Task ConnectDeviceAsync(BluetoothSource selected, bool isReconnect, CancellationToken cancellationToken)
    {
        if (_connecting || _isExiting || cancellationToken.IsCancellationRequested)
            return;

        if (_activeConnection is not null)
        {
            var activeState = GetConnectionState(_activeConnection);
            if (string.Equals(_activeDeviceId, selected.Id, StringComparison.Ordinal) &&
                activeState == AudioPlaybackConnectionState.Opened)
            {
                if (!isReconnect)
                {
                    SetStatus($"Already connected · {selected.Name}", StatusTone.Success);
                    SetAudioStatus("Live");
                }
                return;
            }

            if (activeState != AudioPlaybackConnectionState.Closed)
            {
                if (!isReconnect)
                    SetStatus("Disconnect the active device before switching.", StatusTone.Warning);
                return;
            }

            DisconnectActiveConnection();
        }

        _connecting = true;
        _connectionAttemptDeviceId = selected.Id;
        Volatile.Write(ref _openedStateSeen, 0);
        var openedSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _openedSignal = openedSignal;
        SetAudioStatus("Connecting");
        UpdateControls();
        AudioPlaybackConnection? candidate = null;

        try
        {
            SetStatus(isReconnect
                ? $"Reconnecting to {selected.Name}…"
                : $"Connecting to {selected.Name}…");
            cancellationToken.ThrowIfCancellationRequested();
            candidate = AudioPlaybackConnection.TryCreateFromId(selected.Id);
            if (candidate is null)
            {
                SetStatus("Could not create audio receiver. Check pairing and driver.", StatusTone.Error);
                return;
            }

            // Own the connection before StartAsync/OpenAsync; state events may arrive during either await.
            var connection = candidate;
            connection.StateChanged += OnConnectionStateChanged;
            _activeConnection = connection;
            _activeDeviceId = selected.Id;
            _activeDeviceName = selected.Name;
            _activeDeviceGainRestored = false;
            candidate = null;

            await connection.StartAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(connection, _activeConnection))
                return;

            SetStatus("Opening audio stream…");
            AudioPlaybackConnectionOpenResult result;
            try
            {
                result = await TimedOperation.RunAsync(
                    token => connection.OpenAsync().AsTask(token),
                    ConnectionOpenTimeout,
                    cancellationToken);
            }
            catch (TimeoutException)
            {
                if (ReferenceEquals(connection, _activeConnection))
                    DisconnectActiveConnection("Timed out opening stream. Try reconnecting.", StatusTone.Warning);
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(connection, _activeConnection))
                return;

            Exception? extendedError = null;
            try { extendedError = result.ExtendedError; }
            catch (Exception) { /* ExtendedError is optional diagnostic information. */ }

            if (result.Status != AudioPlaybackConnectionOpenResultStatus.Success)
            {
                var reason = result.Status switch
                {
                    AudioPlaybackConnectionOpenResultStatus.RequestTimedOut => "Connection timed out.",
                    AudioPlaybackConnectionOpenResultStatus.DeniedBySystem => "Windows denied the audio connection.",
                    _ => $"Could not open audio connection ({result.Status})."
                };
                if (extendedError is not null)
                    reason += $" Error 0x{extendedError.HResult:X8}: {extendedError.Message}";
                DisconnectActiveConnection(reason + " Check device media audio and Bluetooth driver.", StatusTone.Error);
                return;
            }

            if (IsConnectionOpen(connection))
            {
                SetConnectedStatus(selected.Name);
                return;
            }

            SetStatus("Awaiting signal…");
            var timeoutTask = Task.Delay(ConnectionOpenTimeout, cancellationToken);
            var completedTask = await Task.WhenAny(openedSignal.Task, timeoutTask);
            cancellationToken.ThrowIfCancellationRequested();
            if (completedTask == openedSignal.Task && openedSignal.Task.IsCompletedSuccessfully &&
                IsConnectionOpen(connection))
            {
                SetConnectedStatus(selected.Name);
                return;
            }

            // Do not leave a half-open connection owned by the form after timeout.
            DisconnectActiveConnection(
                GetConnectionState(connection) == AudioPlaybackConnectionState.Closed
                    ? "Stream stayed closed. Check device media audio and retry."
                    : "Timed out opening stream. Try reconnecting.",
                StatusTone.Warning);
        }
        catch (OperationCanceledException)
        {
            if (_activeConnection is not null && string.Equals(_activeDeviceId, selected.Id, StringComparison.Ordinal))
                DisconnectActiveConnection("Retry cancelled.");
        }
        catch (Exception ex)
        {
            var message = FriendlyError(ex);
            if (_activeConnection is not null && string.Equals(_activeDeviceId, selected.Id, StringComparison.Ordinal))
                DisconnectActiveConnection($"Could not connect: {message}", StatusTone.Error);
            else
                SetStatus($"Could not connect: {message}", StatusTone.Error);
        }
        finally
        {
            _connectionAttemptDeviceId = null;
            if (candidate is not null)
            {
                try { candidate.StateChanged -= OnConnectionStateChanged; }
                catch (Exception) { }
                try { candidate.Dispose(); }
                catch (Exception) { }
            }

            if (ReferenceEquals(_openedSignal, openedSignal))
            {
                _openedSignal?.TrySetCanceled();
                _openedSignal = null;
            }
            _connecting = false;
            if (!_isLive && !_autoReconnectRunning && _activeConnection is null && _audioStatusLabel.Text == "Connecting")
                SetAudioStatus("Standby");
            UpdateControls();
        }
    }

    private async Task AutoReconnectAsync(BluetoothSource device)
    {
        if (_autoReconnectRunning || _isExiting)
            return;

        _autoReconnectRunning = true;
        _reconnectCancellation = new CancellationTokenSource();
        var token = _reconnectCancellation.Token;
        SetAudioStatus("Connecting");
        UpdateControls();

        try
        {
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                token.ThrowIfCancellationRequested();
                if (_isExiting || _activeConnection is not null)
                    return;

                SetStatus($"Signal lost — retry {attempt}/5…", StatusTone.Warning);
                await Task.Delay(TimeSpan.FromSeconds(attempt + 1), token);
                token.ThrowIfCancellationRequested();
                if (_isExiting || _activeConnection is not null)
                    return;

                await ConnectDeviceAsync(device, isReconnect: true, cancellationToken: token);
                if (_activeConnection is not null && GetConnectionState(_activeConnection) == AudioPlaybackConnectionState.Opened)
                    return;
            }

            if (!_isExiting && _activeConnection is null)
                SetStatus("Reconnect paused. Select a device to retry.", StatusTone.Warning);
        }
        catch (OperationCanceledException)
        {
            // User cancelled the retry or the application is closing.
        }
        finally
        {
            _autoReconnectRunning = false;
            _reconnectCancellation?.Dispose();
            _reconnectCancellation = null;
            if (!_isLive && _activeConnection is null && _audioStatusLabel.Text == "Connecting")
                SetAudioStatus("Disconnected");
            UpdateControls();
        }
    }

    private void CancelAutoReconnect()
    {
        _reconnectCancellation?.Cancel();
        if (_autoReconnectRunning)
            SetStatus("Retry cancelled.", StatusTone.Neutral);
    }

    private void HandleUnexpectedDisconnect(string deviceId, string deviceName, string message)
    {
        var target = new BluetoothSource(deviceId, deviceName);
        DisconnectActiveConnection(message, StatusTone.Warning);
        if (!_isExiting && !_autoReconnectRunning)
            _ = AutoReconnectAsync(target);
    }

    private void SetConnectedStatus(string deviceName)
    {
        _isLive = true;
        _deviceList.ActiveDeviceId = _activeDeviceId;
        if (!string.IsNullOrWhiteSpace(_activeDeviceId))
        {
            _lastDeviceId = _activeDeviceId;
            SaveLastDeviceId(_activeDeviceId);
        }
        SetStatus($"Connected · {deviceName}", StatusTone.Success);
        SetAudioStatus("Live");
        _trayIcon.Text = TruncateTrayText($"Audriva — {deviceName}");
        _audioSessionTimer.Stop();
        RefreshPhoneAudioSession();
        if (_activeConnection is not null)
            _audioSessionTimer.Start();
    }

    private bool IsConnectionOpen(AudioPlaybackConnection connection) =>
        connection.State == AudioPlaybackConnectionState.Opened ||
        (Volatile.Read(ref _openedStateSeen) == 1 && connection.State != AudioPlaybackConnectionState.Closed);

    private void OnConnectionStateChanged(AudioPlaybackConnection sender, object args)
    {
        // Ignore late callbacks from a connection that has already been replaced or disposed.
        if (!ReferenceEquals(sender, Volatile.Read(ref _activeConnection)))
            return;

        AudioPlaybackConnectionState state;
        try { state = sender.State; }
        catch (Exception) { return; }

        if (state == AudioPlaybackConnectionState.Opened)
        {
            Volatile.Write(ref _openedStateSeen, 1);
            _openedSignal?.TrySetResult(true);
        }
        else if (state == AudioPlaybackConnectionState.Closed && _connecting)
        {
            // Opened then closed within the same attempt must not count as a live connection.
            Volatile.Write(ref _openedStateSeen, 0);
        }

        PostToUi(() =>
        {
            if (!ReferenceEquals(sender, _activeConnection) || _isExiting)
                return;

            if (state == AudioPlaybackConnectionState.Opened)
            {
                AudioPlaybackConnectionState current;
                try { current = sender.State; }
                catch (Exception) { return; }
                if (current == AudioPlaybackConnectionState.Opened)
                    SetConnectedStatus(GetDeviceName(_activeDeviceId));
            }
            else if (state == AudioPlaybackConnectionState.Closed && !_connecting)
            {
                var deviceId = _activeDeviceId;
                var deviceName = GetDeviceName(deviceId);
                if (!string.IsNullOrWhiteSpace(deviceId) && Volatile.Read(ref _openedStateSeen) == 1)
                    HandleUnexpectedDisconnect(deviceId, deviceName, "Signal lost.");
                else
                    DisconnectActiveConnection("Connection closed. Press Connect to retry.", StatusTone.Warning);
            }
        });
    }

    private void DisconnectByUser()
    {
        CancelAutoReconnect();
        DisconnectActiveConnection("Connection closed.");
    }

    private void DisconnectActiveConnection(string? status = null, StatusTone tone = StatusTone.Neutral)
    {
        _audioSessionTimer.Stop();
        ResetPhoneAudioControls(resetInterval: false);
        try { _audioSessionVolume.Reset(); }
        catch (ObjectDisposedException) { }
        _isLive = false;
        _deviceList.ActiveDeviceId = null;
        SetAudioStatus(_activeConnection is null ? "Standby" : _autoReconnectRunning ? "Connecting" : "Disconnected");

        var connection = _activeConnection;
        _activeConnection = null;
        _activeDeviceId = null;
        _activeDeviceName = null;
        _activeDeviceGainRestored = false;
        _openedSignal?.TrySetCanceled();
        _openedSignal = null;
        Volatile.Write(ref _openedStateSeen, 0);

        if (connection is not null)
        {
            try { connection.StateChanged -= OnConnectionStateChanged; }
            catch (Exception) { }
            // AudioPlaybackConnection implements WinRT IClosable. The C# projection maps
            // IClosable.Close() to Dispose(), so this is the close call.
            try { connection.Dispose(); }
            catch (Exception) { }
        }

        _trayIcon.Text = "Audriva — Standby";
        if (!string.IsNullOrWhiteSpace(status))
            SetStatus(status, tone);
        else if (connection is not null)
            SetStatus("Connection closed.");
        UpdateControls();
    }

    private void RefreshPhoneAudioSession()
    {
        if (_isExiting || _activeConnection is null)
            return;

        AudioSessionVolumeController.AudioSessionSnapshot snapshot;
        try
        {
            snapshot = _audioSessionVolume.Refresh(_activeDeviceName);
        }
        catch (Exception ex)
        {
            // A transient Core Audio / device-switch failure must not crash the UI timer.
            ResetPhoneAudioControls(resetInterval: true);
            SetAudioStatus("Live");
            SetToolTipIfChanged(_audioStatusLabel, ref _lastAudioStatusTip,
                $"Windows audio-session inspection failed: {FriendlyError(ex)}");
            UpdateControls();
            return;
        }

        _audioSessionAvailable = snapshot.Available;
        _audioSessionTimer.Interval = snapshot.Available
            ? AudioSessionAvailableRefreshMs
            : AudioSessionUnavailableRefreshMs;
        if (!snapshot.Available)
        {
            ResetPhoneAudioControls(resetInterval: true);
            SetAudioStatus("Live");
            SetToolTipIfChanged(_audioStatusLabel, ref _lastAudioStatusTip, snapshot.Error is null
                ? "Bluetooth connection is open, but Windows has not listed an A2DP audio stream for this phone. Input gain stays disabled until the phone's stream appears."
                : $"Windows audio-session inspection failed: {snapshot.Error}");
            SetToolTipIfChanged(_phoneVolumeTrackBar, ref _lastVolumeTip,
                "The control stays disabled until Windows lists an A2DP audio session for this phone. It never changes system master volume.");
            UpdateControls();
            return;
        }

        // Optional per-phone memory: apply the saved slider level once per
        // connection, after Windows has exposed the phone's audio stream.
        if (_rememberInputGain && !_activeDeviceGainRestored && !string.IsNullOrWhiteSpace(_activeDeviceId))
        {
            _activeDeviceGainRestored = true;
            if (_inputGainMemory.GetSavedPercent(_activeDeviceId) is int savedPercent &&
                _audioSessionVolume.SetVolume(SliderToGain(savedPercent)))
            {
                snapshot = snapshot with { Volume = SliderToGain(savedPercent) };
            }
        }

        SetAudioStatus("Live");
        SetToolTipIfChanged(_audioStatusLabel, ref _lastAudioStatusTip, "Phone A2DP audio session found.");
        SetToolTipIfChanged(_phoneVolumeTrackBar, ref _lastVolumeTip, "Adjust the phone's incoming audio stream only.");
        _phoneMuted = snapshot.Muted;
        _phoneVolumeTrackBar.Muted = _phoneMuted;
        UpdateMuteButtonState();
        ApplyVolumeReadoutColor();

        if (!_phoneVolumeTrackBar.IsDragging)
        {
            _suppressVolumeEvents = true;
            try
            {
                var level = GainToSlider(snapshot.Volume);
                _lastAppliedGainPercent = level;
                _phoneVolumeTrackBar.Value = level;
                _phoneVolumeValueLabel.Text = $"{level}%";
            }
            finally
            {
                _suppressVolumeEvents = false;
            }
        }

        UpdateControls();
    }

    private void UpdateHeadsetWarningTimerState()
    {
        if (_isExiting || IsDisposed || Disposing)
            return;
        var shouldRun = Visible && WindowState != FormWindowState.Minimized;
        if (shouldRun && !_headsetWarningTimer.Enabled)
        {
            RefreshHeadsetCallQuality();
            _headsetWarningTimer.Start();
        }
        else if (!shouldRun && _headsetWarningTimer.Enabled)
        {
            _headsetWarningTimer.Stop();
        }
    }

    private void RefreshHeadsetCallQuality()
    {
        if (_isExiting || IsDisposed || Disposing)
            return;

        HeadsetCallQualityMonitor.Snapshot snapshot;
        try
        {
            snapshot = HeadsetCallQualityMonitor.Detect();
        }
        catch (Exception)
        {
            // The warning is a best-effort hint; an unexpected audio-stack failure stays silent.
            snapshot = HeadsetCallQualityMonitor.Snapshot.None;
        }

        ApplyHeadsetCallQuality(snapshot);
    }

    private void ApplyHeadsetCallQuality(HeadsetCallQualityMonitor.Snapshot snapshot)
    {
        var active = snapshot.Active;
        var appName = active && !string.IsNullOrWhiteSpace(snapshot.AppName) ? snapshot.AppName.Trim() : null;
        var multiple = active && snapshot.Multiple;
        if (_headsetCallQualityActive == active &&
            _headsetCallQualityMultiple == multiple &&
            string.Equals(_headsetCallQualityApp, appName, StringComparison.OrdinalIgnoreCase))
            return;

        _headsetCallQualityActive = active;
        _headsetCallQualityApp = appName;
        _headsetCallQualityMultiple = multiple;

        var closeClause = appName is null || !multiple
            ? "Close it or choose another microphone for it"
            : "Close them or choose another microphone for each";
        var tooltip = active
            ? $"{DescribeHeadsetHolder(withOpen: false)}. Windows keeps the headset in Hands-Free call mode until the microphone is released. {closeClause}, or turn off Handsfree Telephony for the headset."
            : string.Empty;
        _callQualityLabel.AccessibleDescription = active ? $"{CallQualityWarningText}. {tooltip}" : CallQualityWarningText;
        _toolTip.SetToolTip(_callQualityLabel, tooltip);
        if (_bodyPanel is not null)
        {
            _bodyPanel.RowStyles[CallQualityRow].Height = active ? ScalePx(28) : 0;
            _bodyPanel.PerformLayout();
        }
        if (_callQualityRow is not null)
            _callQualityRow.Visible = active;
    }

    private string DescribeHeadsetHolder(bool withOpen)
    {
        if (string.IsNullOrWhiteSpace(_headsetCallQualityApp))
            return withOpen
                ? "Another app is holding your Bluetooth headset's microphone open."
                : "Another app is holding your Bluetooth headset's microphone";
        var verb = _headsetCallQualityMultiple ? "are" : "is";
        return withOpen
            ? $"{_headsetCallQualityApp} {verb} holding your Bluetooth headset's microphone open."
            : $"{_headsetCallQualityApp} {verb} holding your Bluetooth headset's microphone";
    }

    private void ShowCallQualityHelp()
    {
        using var dialog = new CallQualityHelpDialog(
            _currentPalette,
            _darkMode,
            _bodyFont,
            _semiBoldFont,
            _smallFont,
            DescribeHeadsetHolder(withOpen: true),
            OpenSoundSettings,
            DeviceDpi / 96f);
        dialog.ShowDialog(this);
    }

    private int ScalePx(float pixels) => (int)Math.Round(pixels * (DeviceDpi / 96f));

    private void SetToolTipIfChanged(Control control, ref string? lastText, string text)
    {
        if (string.Equals(lastText, text, StringComparison.Ordinal))
            return;
        lastText = text;
        _toolTip.SetToolTip(control, text);
    }

    private void ResetPhoneAudioControls(bool resetInterval)
    {
        _audioSessionAvailable = false;
        if (resetInterval)
            _audioSessionTimer.Interval = AudioSessionUnavailableRefreshMs;
        _phoneMuted = false;
        _lastAppliedGainPercent = -1;
        _phoneVolumeTrackBar.Muted = false;
        _phoneVolumeValueLabel.Text = "—";
        UpdateMuteButtonState();
        ApplyVolumeReadoutColor();
    }

    private void MarkAudioSessionUnavailable()
    {
        ResetPhoneAudioControls(resetInterval: true);
        SetAudioStatus("Live");
        UpdateControls();
    }

    private void OnPhoneVolumeChanged()
    {
        var level = _phoneVolumeTrackBar.Value;
        _phoneVolumeValueLabel.Text = $"{level}%";
        if (_suppressVolumeEvents || !_audioSessionAvailable || _activeConnection is null)
            return;

        if (level != _lastAppliedGainPercent)
        {
            if (!_audioSessionVolume.SetVolume(SliderToGain(level)))
            {
                MarkAudioSessionUnavailable();
                return;
            }
            _lastAppliedGainPercent = level;
        }

        if (_phoneMuted)
        {
            if (!_audioSessionVolume.SetMuted(false))
            {
                MarkAudioSessionUnavailable();
                return;
            }
            _phoneMuted = false;
            _phoneVolumeTrackBar.Muted = false;
            UpdateMuteButtonState();
            ApplyVolumeReadoutColor();
        }

        if (_rememberInputGain && !string.IsNullOrWhiteSpace(_activeDeviceId))
            _inputGainMemory.SavePercent(_activeDeviceId, level);
    }

    private void UpdateMuteButtonState()
    {
        _phoneMuteButton.Text = _phoneMuted ? "Unmute" : "Mute";
        _phoneMuteButton.AccessibleName = _phoneMuted ? "Unmute phone stream" : "Mute phone stream";
        _phoneMuteButton.AccessibleDescription = _phoneMuted
            ? "The phone audio stream is muted. Activate to unmute it. System volume and other apps are not affected."
            : "Mute the phone audio stream without changing system volume or other apps.";
    }

    private void TogglePhoneMute()
    {
        if (!_audioSessionAvailable || _activeConnection is null)
            return;

        var nextMuted = !_phoneMuted;
        if (!_audioSessionVolume.SetMuted(nextMuted))
        {
            MarkAudioSessionUnavailable();
            return;
        }

        _phoneMuted = nextMuted;
        _phoneVolumeTrackBar.Muted = _phoneMuted;
        UpdateMuteButtonState();
        ApplyVolumeReadoutColor();
    }

    // NotifyIcon.Text rejects strings longer than 63 characters.
    private static string TruncateTrayText(string text) =>
        text.Length > 63 ? text[..63] : text;

    private static float SliderToGain(int value) => Math.Clamp(value, 0, 100) / 100f;

    private static int GainToSlider(float gain) =>
        (int)Math.Round(Math.Clamp(gain, 0f, 1f) * 100f);

    private void UpdateControls()
    {
        if (IsDisposed)
            return;

        var hasSelection = _deviceList.SelectedItem is BluetoothSource;
        _emptyDevicesLabel.Visible = _deviceList.Items.Count == 0;
        _connectButton.Text = _autoReconnectRunning ? "Stop" : "Connect";
        _connectButton.Enabled = _autoReconnectRunning || (hasSelection && !_connecting && _activeConnection is null);
        _disconnectButton.Enabled = _activeConnection is not null && !_connecting;
        _refreshButton.Enabled = !_connecting;
        _trayDisconnectItem.Enabled = (_activeConnection is not null && !_connecting) || _autoReconnectRunning;
        _phoneVolumeTrackBar.Enabled = _activeConnection is not null && _audioSessionAvailable;
        _phoneVolumeTrackBar.Muted = _phoneMuted;
        _phoneMuteButton.Enabled = _activeConnection is not null && _audioSessionAvailable;
        SyncTrayMenuState();
        ApplyAudioStatusColor();
        ApplyVolumeReadoutColor();
    }

    private void SetStatus(string message, StatusTone tone = StatusTone.Neutral)
    {
        if (_isExiting || IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
        {
            PostToUi(() => SetStatus(message, tone));
            return;
        }

        _statusTone = tone;
        _statusLabel.Text = message;
        _statusLabel.AccessibleName = $"Connection status: {message}";
        _statusLabel.AccessibleDescription = message;
        ApplyStatusTone();
    }

    private void SetAudioStatus(string message)
    {
        if (_isExiting || IsDisposed || !IsHandleCreated)
            return;
        if (InvokeRequired)
        {
            PostToUi(() => SetAudioStatus(message));
            return;
        }
        _audioStatusLabel.Text = message;
        _audioStatusLabel.AccessibleName = $"Audio status: {message}";
        _audioStatusLabel.AccessibleDescription = message;
        ApplyAudioStatusColor();
    }

    private void PostToUi(Action action)
    {
        if (_isExiting || IsDisposed || !IsHandleCreated)
            return;

        try
        {
            if (InvokeRequired)
                BeginInvoke(action);
            else
                action();
        }
        catch (ObjectDisposedException) { /* The window has already been disposed. */ }
        catch (InvalidOperationException) { /* The window is closing. */ }
    }

    private static AudioPlaybackConnectionState? GetConnectionState(AudioPlaybackConnection? connection)
    {
        if (connection is null)
            return null;

        try { return connection.State; }
        catch (Exception)
        {
            // Unknown is not equivalent to Closed. Callers must not tear down a
            // possibly live Bluetooth connection after a transient state-read error.
            return null;
        }
    }

    private static string FriendlyError(Exception ex)
    {
        var message = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
        message = message.Replace('\r', ' ').Replace('\n', ' ');
        var result = $"{message} (0x{ex.HResult:X8})";
        return result.Length > 180 ? result[..180] + "…" : result;
    }

    private void OpenSoundSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open audio settings: {FriendlyError(ex)}", StatusTone.Error);
        }
    }

    private void OpenReleasesPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ReleasesUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _trayIcon.BalloonTipTitle = AppTitle;
            _trayIcon.BalloonTipText = $"Could not open the Releases page: {FriendlyError(ex)}";
            _trayIcon.BalloonTipIcon = ToolTipIcon.Error;
            _trayIcon.ShowBalloonTip(3000);
        }
    }

    private void HideToTray(bool showNotice)
    {
        if (_isExiting || IsDisposed || Disposing)
            return;

        // Do not leave the hidden form in the Minimized state; restore it first
        // so a later tray/secondary-instance activation cannot immediately hide it.
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        _trayIcon.Visible = true;
        Hide();
        PauseAllWorkForTray();
        if (showNotice && !_trayNoticeShown)
        {
            _trayNoticeShown = true;
            _trayIcon.BalloonTipTitle = AppTitle;
            _trayIcon.BalloonTipText = "Hidden in the tray.";
            _trayIcon.ShowBalloonTip(1800);
        }
    }

    private void RestoreFromTray()
    {
        if (_isExiting || IsDisposed || Disposing)
            return;

        // Set the state before showing the form. Showing a minimized hidden form
        // first can raise Resize and re-hide it on some WinForms/Windows builds.
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        ShowInTaskbar = true;
        if (!Visible)
            Show();

        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        BringToFront();
        Activate();
        _events?.SyncLifecycle();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.ActivateExistingMessage)
        {
            RestoreFromTray();
            m.Result = IntPtr.Zero;
            return;
        }

        base.WndProc(ref m);
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
    }

    private bool _ownedResourcesDisposed;

    private void ReleaseOwnedResources()
    {
        if (_ownedResourcesDisposed)
            return;
        _ownedResourcesDisposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _audioStatusLabel.IsPulsing = false;
        CancelAutoReconnect();
        _events?.Dispose();
        _events = null;
        _crossfadeOverlay?.EndAndDispose();
        ConstellationHeaderRenderer.ReleaseCache();
        _devClickClock.Stop();
        _themeTransitionTimer.Stop();
        _themeTransitionClock.Stop();
        _themeTransitionTimer.Dispose();
        _audioSessionTimer.Stop();
        _headsetWarningTimer.Stop();
        StopDeviceWatcher();
        DisconnectActiveConnection();
        _audioSessionTimer.Dispose();
        _headsetWarningTimer.Dispose();
        _audioSessionVolume.Dispose();
        _toolTip.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayMenu.Dispose();
        _applicationIcon?.Dispose();
        _applicationIcon = null;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Accessibility or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
            return;
        if (_isExiting || IsDisposed || Disposing)
            return;
        if (IsHandleCreated && InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(RefreshSystemThemePreferences));
            }
            catch (InvalidOperationException) { }
            return;
        }
        RefreshSystemThemePreferences();
    }

    private void RefreshSystemThemePreferences()
    {
        if (_isExiting || IsDisposed || Disposing)
            return;
        if (_themeTransitionTimer.Enabled)
        {
            _themeTransitionTimer.Stop();
            _themeTransitionClock.Stop();
            _crossfadeOverlay?.EndAndDispose();
            if (_headerPanel is not null) _headerPanel.Visible = true;
            if (_bodyPanel is not null) _bodyPanel.Visible = true;
            _currentUniverseOpacity = _targetUniverseOpacity;
            _currentToggleValue = _toggleTargetValue;
            _themeButton.SetValue(_toggleTargetValue);
        }
        _currentPalette = CreateThemePalette(_darkMode);
        _transitionStartPalette = _currentPalette;
        _transitionTargetPalette = _currentPalette;
        ApplyTheme(_currentPalette, transitionComplete: true);
        _events?.SyncLifecycle();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray(showNotice: true);
            return;
        }

        _isExiting = true;
        ReleaseOwnedResources();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _isExiting = true;
            ReleaseOwnedResources();
        }

        base.Dispose(disposing);

        if (disposing)
        {
            _bodyFont.Dispose();
            _semiBoldFont.Dispose();
            _smallFont.Dispose();
            _listFont.Dispose();
            _readoutFont.Dispose();
        }
    }

    private enum StatusTone
    {
        Neutral,
        Success,
        Warning,
        Error
    }
}
