using System.ComponentModel;
using System.Runtime.CompilerServices;
using SoundPartyCompanion.App.Infrastructure;
using SoundPartyCompanion.Core.Audio;
using SoundPartyCompanion.Core.Devices;
using SoundPartyCompanion.Core.Diagnostics;
using SoundPartyCompanion.Core.Media;
using SoundPartyCompanion.Core.Settings;

namespace SoundPartyCompanion.App.ViewModels;

public sealed class LowBatteryReminderEventArgs(int percent, int threshold) : EventArgs
{
    public int Percent { get; } = percent;
    public int Threshold { get; } = threshold;
}

public sealed class ConnectionStatusViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IConnectionMonitor _monitor;
    private readonly IAudioEndpointController _audioController;
    private readonly IMediaSessionController _mediaController;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly IAppLogger? _logger;
    private readonly CancellationTokenSource _runtimeCancellation = new();
    private readonly SemaphoreSlim _audioRefreshGate = new(1, 1);
    private readonly SemaphoreSlim _mediaRefreshGate = new(1, 1);
    private readonly SemaphoreSlim _settingsGate = new(1, 1);
    private SpeakerAudioSnapshot _audioSnapshot = SpeakerAudioSnapshot.Unavailable(DateTimeOffset.UtcNow);
    private VolumeWatch? _volumeWatch;
    private SpeakerMediaSnapshot _mediaSnapshot = SpeakerMediaSnapshot.Empty(DateTimeOffset.UtcNow);
    private AppSettings _settings;
    private SpeakerConnectionState _connectionState = SpeakerConnectionState.PairedOffline;
    private string? _connectedDeviceKey;
    private Guid? _connectedContainerId;
    private int _connectionVersion;
    private WidgetDisplayMode _widgetMode = WidgetDisplayMode.Compact;
    private bool _expandedRequested;
    private bool _offlineDetailsRequested;
    private string _deviceName = "小米蓝牙音箱 Pro";
    private string _statusText = "正在检查连接";
    private string _detailText = "等待 Windows 蓝牙状态";
    private string _audioSummaryText = "音频控制将在连接后可用";
    private string _nowPlayingText = "无活动媒体";
    private string _trackTitle = "无活动媒体";
    private string _trackArtist = "等待播放器";
    private string _muteCommandText = "静音";
    private string _playPauseCommandText = "播放";
    private string _playPauseGlyph = "▶";
    private string _lastCheckedText = string.Empty;
    private string _batteryText = "--";
    private string _batteryDetailText = "设备未提供电量数据";
    private double _volumePercent;
    private double _batteryPercent;
    private bool _isMuted;
    private bool _isCurrentOutput;
    private bool _isConnected;
    private bool _hasMediaSession;
    private bool _hasBattery;
    private bool _isLowBattery;
    private bool _isCriticalBattery;
    private string _batteryDisplayText = "--";
    private bool _batteryReminderInitialized;
    private bool _disposed;
    private bool _mediaControlPending;
    private int _mediaControlVersion;
    private string _mediaControlStatus = string.Empty;
    public string MediaDetailText => string.IsNullOrEmpty(_mediaControlStatus) ? TrackArtist : _mediaControlStatus;
    public string VolumeDisplayText => ReportedVolumePercent is double value ? $"{Math.Round(value):0}%" : "--";
    public string VolumeValueText => ReportedVolumePercent is double value ? $"{Math.Round(value):0}" : "--";
    public bool IsVolumeAvailable => CanAdjustVolume;

    public ConnectionStatusViewModel(
        IConnectionMonitor monitor,
        IAudioEndpointController audioController,
        IMediaSessionController mediaController,
        IAppSettingsStore settingsStore,
        IStartupManager startupManager,
        AppSettings initialSettings,
        IAppLogger? logger = null,
        ISpeakerEqualizer? equalizer = null)
    {
        _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        _audioController = audioController ?? throw new ArgumentNullException(nameof(audioController));
        _mediaController = mediaController ?? throw new ArgumentNullException(nameof(mediaController));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _logger = logger;
        if (equalizer is not null)
        {
            Equalizer = new EqualizerViewModel(equalizer);
            Equalizer.PropertyChanged += HandleEqualizerChanged;
        }
        _settings = AppSettingsRules.Normalize(initialSettings) with
        {
            StartWithWindows = startupManager.IsEnabled
        };

        VolumeUpCommand = new AsyncRelayCommand(() => ChangeVolumeAsync(5), () => CanAdjustVolume);
        VolumeDownCommand = new AsyncRelayCommand(() => ChangeVolumeAsync(-5), () => CanAdjustVolume);
        ToggleMuteCommand = new AsyncRelayCommand(ToggleMuteAsync, () => IsConnected && _audioSnapshot.IsMuted.HasValue);
        SetAsCurrentOutputCommand = new AsyncRelayCommand(SetAsCurrentOutputAsync, () => CanSetAsCurrentOutput);
        PreviousCommand = new AsyncRelayCommand(PreviousAsync, () => !_mediaControlPending && _mediaSnapshot.CanSkipPrevious);
        PlayPauseCommand = new AsyncRelayCommand(PlayPauseAsync, () => !_mediaControlPending && _mediaSnapshot.CanPlayPause);
        NextCommand = new AsyncRelayCommand(NextAsync, () => !_mediaControlPending && _mediaSnapshot.CanSkipNext);
        ToggleExpandedCommand = new AsyncRelayCommand(ToggleExpandedAsync, () => IsConnected);
        CollapseCommand = new AsyncRelayCommand(CollapseAsync, () => WidgetMode == WidgetDisplayMode.Expanded);
        CloseOfflineDetailsCommand = new AsyncRelayCommand(CloseOfflineDetailsAsync, () => WidgetMode == WidgetDisplayMode.OfflineDetails);
        RefreshConnectionCommand = new AsyncRelayCommand(() => RefreshAsync(_runtimeCancellation.Token));
        OpenBluetoothSettingsCommand = new AsyncRelayCommand(() => RaiseAndCompleteAsync(BluetoothSettingsRequested));
        OpenSettingsCommand = new AsyncRelayCommand(() => RaiseAndCompleteAsync(SettingsRequested));
        ResetPositionCommand = new AsyncRelayCommand(() => RaiseAndCompleteAsync(WindowPositionResetRequested));

        _monitor.ConnectionChanged += HandleConnectionChanged;
        ApplySnapshot(_monitor.Current);
        _ = MonitorRuntimeAsync(() => RefreshAudioAsync(waitForPendingRead: false), _runtimeCancellation.Token);
        _ = MonitorRuntimeAsync(RefreshMediaAsync, _runtimeCancellation.Token);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? SettingsRequested;
    public event EventHandler? WindowPositionResetRequested;
    public event EventHandler? PresentationSettingsChanged;
    public event EventHandler? BluetoothSettingsRequested;
    public event EventHandler<LowBatteryReminderEventArgs>? LowBatteryReminderRequested;

    public EqualizerViewModel? Equalizer { get; }

    public string DeviceName { get => _deviceName; private set => SetField(ref _deviceName, value); }
    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public string DetailText { get => _detailText; private set => SetField(ref _detailText, value); }
    public string AudioSummaryText { get => _audioSummaryText; private set => SetField(ref _audioSummaryText, value); }
    public string NowPlayingText { get => _nowPlayingText; private set => SetField(ref _nowPlayingText, value); }
    public string TrackTitle { get => _trackTitle; private set => SetField(ref _trackTitle, value); }
    public string TrackArtist { get => _trackArtist; private set => SetField(ref _trackArtist, value); }
    public string MuteCommandText { get => _muteCommandText; private set => SetField(ref _muteCommandText, value); }
    public string PlayPauseCommandText { get => _playPauseCommandText; private set => SetField(ref _playPauseCommandText, value); }
    public string PlayPauseGlyph { get => _playPauseGlyph; private set => SetField(ref _playPauseGlyph, value); }
    public string ToggleExpandedCommandText => WidgetMode == WidgetDisplayMode.Expanded ? "收起" : "展开";
    public string LastCheckedText { get => _lastCheckedText; private set => SetField(ref _lastCheckedText, value); }
    public string BatteryText { get => _batteryText; private set => SetField(ref _batteryText, value); }
    public string BatteryDetailText { get => _batteryDetailText; private set => SetField(ref _batteryDetailText, value); }
    public string OptionalFeaturesText => "Bass 与灯效等待协议验证";
    public bool IsConnected { get => _isConnected; private set => SetField(ref _isConnected, value); }
    public bool IsMuted { get => _isMuted; private set => SetField(ref _isMuted, value); }
    public bool IsCurrentOutput { get => _isCurrentOutput; private set => SetField(ref _isCurrentOutput, value); }
    public bool HasMediaSession
    {
        get => _hasMediaSession;
        private set
        {
            if (!SetField(ref _hasMediaSession, value)) return;
            OnPropertyChanged(nameof(WidgetHeight));
        }
    }
    public double VolumePercent { get => _volumePercent; private set => SetField(ref _volumePercent, value); }
    public double? ReportedVolumePercent => IsConnected ? _audioSnapshot.VolumePercent : null;
    public bool? ReportedMuteState => IsConnected ? _audioSnapshot.IsMuted : null;
    public double BatteryPercent { get => _batteryPercent; private set => SetField(ref _batteryPercent, value); }
    public bool HasBattery { get => _hasBattery; private set => SetField(ref _hasBattery, value); }
    public bool IsLowBattery { get => _isLowBattery; private set => SetField(ref _isLowBattery, value); }
    public bool IsCriticalBattery { get => _isCriticalBattery; private set => SetField(ref _isCriticalBattery, value); }
    public string BatteryDisplayText { get => _batteryDisplayText; private set => SetField(ref _batteryDisplayText, value); }

    public WidgetDisplayMode WidgetMode
    {
        get => _widgetMode;
        private set
        {
            if (!SetField(ref _widgetMode, value)) return;
            if (value != WidgetDisplayMode.Expanded && Equalizer is not null) Equalizer.IsOpen = false;
            OnPropertyChanged(nameof(WidgetWidth));
            OnPropertyChanged(nameof(WidgetHeight));
            OnPropertyChanged(nameof(ToggleExpandedCommandText));
            CollapseCommand.NotifyCanExecuteChanged();
            CloseOfflineDetailsCommand.NotifyCanExecuteChanged();
        }
    }

    public double WidgetWidth => WidgetMode switch
    {
        WidgetDisplayMode.Offline => 66,
        WidgetDisplayMode.OfflineDetails => 304,
        WidgetDisplayMode.Expanded => 388,
        _ => 350
    };

    public double WidgetHeight => WidgetMode switch
    {
        WidgetDisplayMode.Offline => 66,
        WidgetDisplayMode.OfflineDetails => 156,
        WidgetDisplayMode.Expanded => HasMediaSession || Equalizer?.IsOpen == true ? 432 : Equalizer is null ? 250 : 288,
        _ => 125
    };

    public bool StartWithWindows
    {
        get => _settings.StartWithWindows;
        set
        {
            if (value != _settings.StartWithWindows) _ = SetStartWithWindowsAsync(value);
        }
    }

    public bool AutoCollapseOffline
    {
        get => _settings.AutoCollapseOffline;
        set => UpdateSettings(_settings with { AutoCollapseOffline = value }, nameof(AutoCollapseOffline), updateMode: true);
    }

    public bool AlwaysOnTop
    {
        get => _settings.AlwaysOnTop;
        set => UpdateSettings(_settings with { AlwaysOnTop = value }, nameof(AlwaysOnTop), presentationChanged: true);
    }

    public double WindowOpacity
    {
        get => _settings.Opacity;
        set => UpdateSettings(_settings with { Opacity = AppSettingsRules.NormalizeOpacity(value) }, nameof(WindowOpacity), presentationChanged: true);
    }

    public bool LowBatteryNotifications
    {
        get => _settings.LowBatteryNotifications;
        set => UpdateSettings(_settings with { LowBatteryNotifications = value }, nameof(LowBatteryNotifications));
    }

    public bool HandsFreeAdvanced
    {
        get => _settings.HandsFreeAdvanced;
        set => UpdateSettings(_settings with { HandsFreeAdvanced = value }, nameof(HandsFreeAdvanced));
    }

    public bool ExperimentalProtocol
    {
        get => _settings.ExperimentalProtocol;
        set => UpdateSettings(_settings with { ExperimentalProtocol = value }, nameof(ExperimentalProtocol));
    }

    public NormalizedWindowPlacement? WindowPlacement => _settings.WindowPlacement;
    public AsyncRelayCommand VolumeUpCommand { get; }
    public AsyncRelayCommand VolumeDownCommand { get; }
    public AsyncRelayCommand ToggleMuteCommand { get; }
    public AsyncRelayCommand SetAsCurrentOutputCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public AsyncRelayCommand PlayPauseCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand ToggleExpandedCommand { get; }
    public AsyncRelayCommand CollapseCommand { get; }
    public AsyncRelayCommand CloseOfflineDetailsCommand { get; }
    public AsyncRelayCommand RefreshConnectionCommand { get; }
    public AsyncRelayCommand OpenBluetoothSettingsCommand { get; }
    public AsyncRelayCommand OpenSettingsCommand { get; }
    public AsyncRelayCommand ResetPositionCommand { get; }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _monitor.RefreshAsync(cancellationToken);
        await RunOnUiAsync(() => ApplySnapshot(_monitor.Current));
    }

    public Task RefreshAudioAsync() => RefreshAudioAsync(waitForPendingRead: true);

    public void CheckLowBatteryReminder()
    {
        var snapshot = _monitor.Current;
        EvaluateLowBatteryReminder(snapshot.Battery, snapshot.IsConnected);
    }

    public Task ActivateWidgetAsync()
    {
        if (WidgetMode == WidgetDisplayMode.Offline)
        {
            _offlineDetailsRequested = true;
            UpdateWidgetMode();
            return Task.CompletedTask;
        }

        return WidgetMode == WidgetDisplayMode.Compact
            ? ToggleExpandedAsync()
            : Task.CompletedTask;
    }

    public Task CollapseWidgetAsync() => CollapseAsync();

    public Task CloseOfflineDetailsAsync()
    {
        _offlineDetailsRequested = false;
        UpdateWidgetMode();
        return Task.CompletedTask;
    }

    public async Task SetVolumeAsync(double value)
    {
        var device = GetConnectedDevice();
        if (device is null || !CanAdjustVolume) return;
        var result = await _audioController.SetVolumeAsync(device, value, _runtimeCancellation.Token);
        ShowAudioControlResult(result);
        await RefreshAudioAsync();
    }

    public Task SaveWindowPlacementAsync(NormalizedWindowPlacement placement)
    {
        UpdateSettings(_settings with { WindowPlacement = placement }, propertyName: null);
        return Task.CompletedTask;
    }

    public void SetAlwaysOnTop(bool value) => AlwaysOnTop = value;

    public void Dispose()
    {
        if (_disposed) return;
        _monitor.ConnectionChanged -= HandleConnectionChanged;
        if (Equalizer is not null)
        {
            Equalizer.PropertyChanged -= HandleEqualizerChanged;
            Equalizer.IsOpen = false;
        }
        _runtimeCancellation.Cancel();
        StopVolumeWatch();
        _disposed = true;
    }

    private async Task SetStartWithWindowsAsync(bool value)
    {
        var applied = await _startupManager.SetEnabledAsync(value, _runtimeCancellation.Token);
        if (!applied || _disposed) return;
        await RunOnUiAsync(() => UpdateSettings(_settings with { StartWithWindows = value }, nameof(StartWithWindows)));
    }

    private Task ToggleExpandedAsync()
    {
        _expandedRequested = WidgetMode != WidgetDisplayMode.Expanded;
        UpdateSettings(_settings with { ManualCollapsed = !_expandedRequested }, propertyName: null);
        UpdateWidgetMode();
        if (WidgetMode == WidgetDisplayMode.Expanded) _ = RefreshAudioAsync();
        return Task.CompletedTask;
    }

    private Task CollapseAsync()
    {
        _expandedRequested = false;
        UpdateSettings(_settings with { ManualCollapsed = true }, propertyName: null);
        UpdateWidgetMode();
        return Task.CompletedTask;
    }

    private Task RaiseAndCompleteAsync(EventHandler? handler)
    {
        handler?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void UpdateSettings(AppSettings settings, string? propertyName, bool updateMode = false, bool presentationChanged = false)
    {
        var normalized = AppSettingsRules.Normalize(settings);
        if (normalized == _settings) return;
        _settings = normalized;
        if (propertyName is not null) OnPropertyChanged(propertyName);
        if (updateMode) UpdateWidgetMode();
        if (presentationChanged) PresentationSettingsChanged?.Invoke(this, EventArgs.Empty);
        _ = PersistSettingsAsync();
    }

    private async Task PersistSettingsAsync()
    {
        var entered = false;
        try
        {
            await _settingsGate.WaitAsync(_runtimeCancellation.Token);
            entered = true;
            await _settingsStore.SaveAsync(_settings, _runtimeCancellation.Token);
        }
        catch (OperationCanceledException) when (_runtimeCancellation.IsCancellationRequested) { }
        finally
        {
            if (entered) _settingsGate.Release();
        }
    }

    private void HandleConnectionChanged(object? sender, SpeakerConnectionChangedEventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.BeginInvoke(() => ApplySnapshot(e.Snapshot));
            return;
        }
        ApplySnapshot(e.Snapshot);
    }

    private void ApplySnapshot(SpeakerConnectionSnapshot snapshot)
    {
        var wasConnected = IsConnected;
        var connectedDeviceKey = snapshot.IsConnected ? snapshot.DeviceKey : null;
        var connectedContainerId = snapshot.IsConnected ? snapshot.ContainerId : null;
        var connectionChanged = wasConnected != snapshot.IsConnected ||
            !string.Equals(_connectedDeviceKey, connectedDeviceKey, StringComparison.Ordinal) ||
            _connectedContainerId != connectedContainerId;
        if (connectionChanged)
        {
            _connectedDeviceKey = connectedDeviceKey;
            _connectedContainerId = connectedContainerId;
            Interlocked.Increment(ref _connectionVersion);
            StopVolumeWatch();
        }
        _connectionState = snapshot.State;
        DeviceName = string.IsNullOrWhiteSpace(snapshot.DisplayName) ? "小米蓝牙音箱 Pro" : snapshot.DisplayName;
        IsConnected = snapshot.IsConnected;
        if (!snapshot.IsConnected) _expandedRequested = false;
        if (snapshot.IsConnected || wasConnected) _offlineDetailsRequested = false;
        LastCheckedText = $"{snapshot.ObservedAt.ToLocalTime():HH:mm:ss} 更新";
        ApplyBattery(snapshot.Battery, snapshot.IsConnected);
        if (!snapshot.IsConnected)
        {
            (StatusText, DetailText) = snapshot.State switch
            {
                SpeakerConnectionState.BluetoothUnavailable => ("电脑蓝牙已关闭", "打开蓝牙后，组件会自动重新检测"),
                SpeakerConnectionState.PairedOffline when snapshot.DeviceKey is null => ("未找到目标音箱", "请确认音箱已与此电脑配对"),
                SpeakerConnectionState.PairedOffline => ("音箱未连接", "打开音箱后会自动恢复连接"),
                _ => throw new ArgumentOutOfRangeException(nameof(snapshot))
            };
        }
        UpdateWidgetMode();
        if (!snapshot.IsConnected || connectionChanged)
        {
            ApplyAudioSnapshot(SpeakerAudioSnapshot.Unavailable(DateTimeOffset.UtcNow));
            ApplyMediaSnapshot(SpeakerMediaSnapshot.Empty(DateTimeOffset.UtcNow));
        }
        ToggleExpandedCommand.NotifyCanExecuteChanged();
        if (snapshot.IsConnected)
        {
            _ = RefreshAudioAsync(waitForPendingRead: false);
            _ = RefreshMediaAsync();
        }
    }

    private void ApplyBattery(SpeakerBatterySnapshot battery, bool isConnected)
    {
        EvaluateLowBatteryReminder(battery, isConnected);
        HasBattery = battery.Percent.HasValue;
        BatteryPercent = battery.Percent ?? 0;
        BatteryText = battery.Percent is int percent ? $"{percent}%" : "--";
        var hasFreshOnlineBattery = isConnected && !battery.IsStale && battery.Percent.HasValue;
        IsCriticalBattery = hasFreshOnlineBattery && battery.Percent <= LowBatteryReminderRules.CriticalThreshold;
        IsLowBattery = hasFreshOnlineBattery && battery.Percent <= LowBatteryReminderRules.WarningThreshold;
        BatteryDisplayText = battery.Percent is int displayPercent
            ? $"{displayPercent}%"
            : "--";

        if (battery.ObservedAt is not DateTimeOffset observedAt)
        {
            BatteryDetailText = isConnected
                ? "设备未提供电量数据"
                : "音箱离线 · 无可用电量缓存";
            return;
        }

        var localTime = observedAt.ToLocalTime().ToString("HH:mm");
        BatteryDetailText = battery.IsStale
            ? isConnected
                ? $"Windows HFP · {localTime} 采集 · 已过期"
                : $"上次电量 · {localTime} 采集 · 音箱已离线"
            : $"Windows HFP · {localTime} 更新";
    }

    private void EvaluateLowBatteryReminder(SpeakerBatterySnapshot battery, bool isConnected)
    {
        if (!isConnected || battery.IsStale || battery.Percent is not int percent)
        {
            return;
        }

        var state = new LowBatteryReminderState(
            _settings.LowBatteryLastObservedPercent,
            _settings.LowBatteryNotifiedThresholds);
        var decision = LowBatteryReminderRules.Evaluate(
            state,
            percent,
            enabled: _batteryReminderInitialized && _settings.LowBatteryNotifications);
        _batteryReminderInitialized = true;

        if (decision.State != state)
        {
            UpdateSettings(_settings with
            {
                LowBatteryLastObservedPercent = decision.State.LastObservedPercent,
                LowBatteryNotifiedThresholds = decision.State.NotifiedThresholds
            }, propertyName: null);
        }

        if (decision.Threshold is int threshold)
        {
            LowBatteryReminderRequested?.Invoke(
                this,
                new LowBatteryReminderEventArgs(percent, threshold));
        }
    }

    private void UpdateWidgetMode() => WidgetMode = WidgetStateRules.Resolve(
        _connectionState,
        _settings.AutoCollapseOffline,
        _expandedRequested,
        _offlineDetailsRequested);

    private bool CanAdjustVolume => IsConnected && _audioSnapshot.HasA2dpEndpoint && _audioSnapshot.VolumePercent.HasValue;
    private bool CanSetAsCurrentOutput => IsConnected && _audioSnapshot.HasA2dpEndpoint && !_audioSnapshot.IsCurrentOutput;

    private static async Task MonitorRuntimeAsync(Func<Task> refreshAsync, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(750));
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await refreshAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task RefreshAudioAsync(bool waitForPendingRead)
    {
        var cancellationToken = _runtimeCancellation.Token;
        var entered = false;
        try
        {
            // Opening the widget requests a fresh read even if a poll is already running.
            entered = await _audioRefreshGate.WaitAsync(
                waitForPendingRead ? Timeout.Infinite : 0, cancellationToken).ConfigureAwait(false);
            if (!entered) return;

            var connectionVersion = Volatile.Read(ref _connectionVersion);
            var device = GetConnectedDevice();
            if (device is null) return;

            var watchAtStart = Volatile.Read(ref _volumeWatch);
            var notificationAtStart = watchAtStart?.Latest;
            SpeakerAudioSnapshot snapshot;
            try
            {
                // Core Audio enumerates endpoints synchronously.
                snapshot = await Task.Run(
                    () => _audioController.GetSnapshotAsync(device, cancellationToken).AsTask(),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                snapshot = SpeakerAudioSnapshot.Unavailable(DateTimeOffset.UtcNow);
            }

            await RunOnUiAsync(() =>
            {
                if (!CanApplyRuntimeSnapshot(device, connectionVersion)) return;

                var endpoint = AudioEndpointSelection.SelectA2dpEndpoint(snapshot.Endpoints);
                if (watchAtStart is not null && ReferenceEquals(_volumeWatch, watchAtStart) &&
                    string.Equals(endpoint?.EndpointId, watchAtStart.EndpointId, StringComparison.Ordinal) &&
                    watchAtStart.Latest is { } latest && !ReferenceEquals(latest, notificationAtStart))
                {
                    // The notification arrived while the older read was in flight.
                    snapshot = snapshot with { VolumePercent = latest.Percent, IsMuted = latest.IsMuted, ObservedAt = latest.ObservedAt };
                }
                ApplyAudioSnapshot(snapshot);
                UpdateVolumeWatch(endpoint?.EndpointId, device, connectionVersion);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        finally
        {
            if (entered) _audioRefreshGate.Release();
        }
    }

    private void UpdateVolumeWatch(string? endpointId, SpeakerDevice device, int connectionVersion)
    {
        if (string.Equals(_volumeWatch?.EndpointId, endpointId, StringComparison.Ordinal)) return;
        StopVolumeWatch();
        if (endpointId is null) return;

        var watch = new VolumeWatch(endpointId);
        _volumeWatch = watch;
        _ = StartVolumeWatchAsync(watch, device, connectionVersion);
    }

    private async Task StartVolumeWatchAsync(VolumeWatch watch, SpeakerDevice device, int connectionVersion)
    {
        IDisposable? subscription = null;
        try
        {
            subscription = await Task.Run(() => _audioController.WatchVolume(
                watch.EndpointId, (percent, isMuted) => HandleVolumeNotification(watch, device, connectionVersion, percent, isMuted)),
                _runtimeCancellation.Token).ConfigureAwait(false);

            await RunOnUiAsync(() =>
            {
                if (!ReferenceEquals(_volumeWatch, watch) || !CanApplyRuntimeSnapshot(device, connectionVersion)) return;
                watch.Subscription = subscription;
                subscription = null;
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        finally
        {
            subscription?.Dispose();
        }
    }

    private void HandleVolumeNotification(VolumeWatch watch, SpeakerDevice device, int connectionVersion, double percent, bool isMuted)
    {
        var notification = new VolumeNotification(percent, isMuted, DateTimeOffset.UtcNow);
        watch.Latest = notification;
        _ = RunOnUiAsync(() =>
        {
            if (!ReferenceEquals(_volumeWatch, watch) || !CanApplyRuntimeSnapshot(device, connectionVersion) ||
                !ReferenceEquals(watch.Latest, notification)) return;

            ApplyAudioSnapshot(_audioSnapshot with
            {
                VolumePercent = notification.Percent,
                IsMuted = notification.IsMuted,
                ObservedAt = notification.ObservedAt
            });
        });
    }

    private void StopVolumeWatch()
    {
        var watch = _volumeWatch;
        _volumeWatch = null;
        watch?.Subscription?.Dispose();
    }

    private sealed record VolumeNotification(double Percent, bool IsMuted, DateTimeOffset ObservedAt);

    private sealed class VolumeWatch(string endpointId)
    {
        public string EndpointId { get; } = endpointId;
        public IDisposable? Subscription { get; set; }
        public volatile VolumeNotification? Latest;
    }

    private async Task RefreshMediaAsync()
    {
        var cancellationToken = _runtimeCancellation.Token;
        var entered = false;
        try
        {
            entered = await _mediaRefreshGate.WaitAsync(0, cancellationToken).ConfigureAwait(false);
            if (!entered) return;

            var connectionVersion = Volatile.Read(ref _connectionVersion);
            var mediaVersion = Volatile.Read(ref _mediaControlVersion);
            var device = GetConnectedDevice();
            if (device is null) return;

            SpeakerMediaSnapshot snapshot;
            try
            {
                snapshot = await Task.Run(
                    () => _mediaController.GetSnapshotAsync(cancellationToken).AsTask(),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                snapshot = SpeakerMediaSnapshot.Empty(DateTimeOffset.UtcNow);
            }

            await RunOnUiAsync(() =>
            {
                if (!_mediaControlPending && mediaVersion == Volatile.Read(ref _mediaControlVersion) &&
                    CanApplyRuntimeSnapshot(device, connectionVersion)) ApplyMediaSnapshot(snapshot);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        finally
        {
            if (entered) _mediaRefreshGate.Release();
        }
    }

    private bool CanApplyRuntimeSnapshot(SpeakerDevice device, int connectionVersion)
    {
        var connection = _monitor.Current;
        return !_runtimeCancellation.IsCancellationRequested && IsConnected && connection.IsConnected &&
            connectionVersion == Volatile.Read(ref _connectionVersion) &&
            connection.ContainerId == device.ContainerId &&
            string.Equals(connection.DeviceKey, device.DeviceKey, StringComparison.Ordinal);
    }

    private void ApplyAudioSnapshot(SpeakerAudioSnapshot snapshot)
    {
        var firstVolumeRead = _logger is not null && snapshot.VolumePercent.HasValue &&
            (!_audioSnapshot.VolumePercent.HasValue ||
             AudioEndpointSelection.SelectA2dpEndpoint(_audioSnapshot.Endpoints)?.EndpointId !=
                 AudioEndpointSelection.SelectA2dpEndpoint(snapshot.Endpoints)?.EndpointId);
        _audioSnapshot = snapshot;
        Equalizer?.SetEndpoint(IsConnected ? AudioEndpointSelection.SelectA2dpEndpoint(snapshot.Endpoints) : null);
        var hasA2dp = snapshot.HasA2dpEndpoint;
        var isCurrentOutput = IsConnected && hasA2dp && snapshot.IsCurrentOutput;
        if (IsConnected)
        {
            (StatusText, DetailText) = isCurrentOutput
                ? ("已连接 · 当前输出", "立体声输出 · A2DP")
                : ("已连接", hasA2dp ? "当前声音未输出到此音箱" : "正在等待音频连接");
        }

        var currentOutputSuffix = isCurrentOutput ? " · 当前输出" : string.Empty;
        if (!IsConnected) AudioSummaryText = "音频控制将在连接后可用";
        else if (!hasA2dp) AudioSummaryText = "正在等待音频连接";
        else if (!snapshot.VolumePercent.HasValue) AudioSummaryText = $"已找到 A2DP 输出，暂时无法读取音量{currentOutputSuffix}";
        else if (snapshot.IsMuted == true) AudioSummaryText = $"已静音 · A2DP{currentOutputSuffix}";
        else AudioSummaryText = $"音量 {Math.Round(snapshot.VolumePercent.Value):0}%{currentOutputSuffix}";

        VolumePercent = _audioSnapshot.VolumePercent ?? 0;
        OnPropertyChanged(nameof(VolumeDisplayText));
        OnPropertyChanged(nameof(VolumeValueText));
        OnPropertyChanged(nameof(IsVolumeAvailable));
        OnPropertyChanged(nameof(ReportedVolumePercent));
        IsMuted = _audioSnapshot.IsMuted == true;
        IsCurrentOutput = isCurrentOutput;
        MuteCommandText = _audioSnapshot.IsMuted switch
        {
            true => "取消静音",
            null when _audioSnapshot.HasA2dpEndpoint => "静音状态未知",
            _ => "静音"
        };
        VolumeUpCommand.NotifyCanExecuteChanged();
        VolumeDownCommand.NotifyCanExecuteChanged();
        ToggleMuteCommand.NotifyCanExecuteChanged();
        SetAsCurrentOutputCommand.NotifyCanExecuteChanged();
        if (firstVolumeRead)
        {
            _logger?.Write(AppLogLevel.Information,
                $"Speaker volume first read. ReadUtc={snapshot.ObservedAt.UtcDateTime:O} DisplayUtc={DateTime.UtcNow:O}");
        }
    }

    private void ApplyMediaSnapshot(SpeakerMediaSnapshot snapshot)
    {
        if (_mediaSnapshot.SessionId != snapshot.SessionId) _mediaControlStatus = string.Empty;
        _mediaSnapshot = snapshot;
        PlayPauseCommandText = _mediaSnapshot.IsPlaying ? "暂停" : "播放";
        PlayPauseGlyph = _mediaSnapshot.IsPlaying ? "Ⅱ" : "▶";
        HasMediaSession = _mediaSnapshot.HasSession;
        NowPlayingText = !_mediaSnapshot.HasSession ? "无活动媒体" : FormatNowPlaying(_mediaSnapshot.TrackTitle, _mediaSnapshot.TrackArtist);
        TrackTitle = _mediaSnapshot.HasSession
            ? (string.IsNullOrWhiteSpace(_mediaSnapshot.TrackTitle) ? "活动媒体" : _mediaSnapshot.TrackTitle.Trim())
            : "无活动媒体";
        TrackArtist = _mediaSnapshot.HasSession
            ? (string.IsNullOrWhiteSpace(_mediaSnapshot.TrackArtist) ? "播放器未提供艺术家" : _mediaSnapshot.TrackArtist.Trim())
            : "等待播放器";
        PreviousCommand.NotifyCanExecuteChanged();
        PlayPauseCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(MediaDetailText));
    }

    private void HandleEqualizerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EqualizerViewModel.IsOpen)) OnPropertyChanged(nameof(WidgetHeight));
    }

    private SpeakerDevice? GetConnectedDevice()
    {
        var snapshot = _monitor.Current;
        return snapshot.IsConnected && !string.IsNullOrWhiteSpace(snapshot.DeviceKey) && !string.IsNullOrWhiteSpace(snapshot.DisplayName)
            ? new SpeakerDevice(snapshot.DeviceKey, snapshot.DisplayName, true, true, snapshot.ObservedAt)
                { ContainerId = snapshot.ContainerId }
            : null;
    }

    private Task ChangeVolumeAsync(double offset) => SetVolumeAsync((_audioSnapshot.VolumePercent ?? 50) + offset);

    private async Task ToggleMuteAsync()
    {
        var device = GetConnectedDevice();
        if (device is null || _audioSnapshot.IsMuted is not bool isMuted) return;
        var result = await _audioController.SetMutedAsync(device, !isMuted, _runtimeCancellation.Token);
        ShowAudioControlResult(result);
        await RefreshAudioAsync();
    }

    private async Task SetAsCurrentOutputAsync()
    {
        var device = GetConnectedDevice();
        if (device is null) return;
        var result = await _audioController.SetAsDefaultOutputAsync(device, _runtimeCancellation.Token);
        ShowAudioControlResult(result);
        if (result == AudioControlResult.Success)
        {
            await Task.Delay(250, _runtimeCancellation.Token);
            await _monitor.RefreshAsync(_runtimeCancellation.Token);
        }
        await RefreshAudioAsync();
    }

    private Task PreviousAsync() => ExecuteMediaAsync(_mediaController.SkipPreviousAsync);
    private Task PlayPauseAsync() => ExecuteMediaAsync(_mediaController.TogglePlayPauseAsync);
    private Task NextAsync() => ExecuteMediaAsync(_mediaController.SkipNextAsync);

    private async Task ExecuteMediaAsync(Func<string, CancellationToken, ValueTask<bool>> execute)
    {
        var sessionId = _mediaSnapshot.SessionId;
        if (sessionId is null || _mediaControlPending) return;
        _mediaControlPending = true;
        Interlocked.Increment(ref _mediaControlVersion);
        SetMediaControlStatus("正在请求播放器…");
        try
        {
            var succeeded = await Task.Run(() => execute(sessionId, _runtimeCancellation.Token).AsTask());
            if (_mediaSnapshot.SessionId == sessionId)
                SetMediaControlStatus(succeeded ? string.Empty : "播放器未执行操作，请在播放器中操作");
        }
        finally
        {
            _mediaControlPending = false;
            Interlocked.Increment(ref _mediaControlVersion);
            SetMediaControlStatus(_mediaControlStatus);
        }
        await RefreshMediaAsync();
    }

    private void SetMediaControlStatus(string status)
    {
        _mediaControlStatus = status;
        OnPropertyChanged(nameof(MediaDetailText));
        PreviousCommand.NotifyCanExecuteChanged();
        PlayPauseCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    private void ShowAudioControlResult(AudioControlResult result)
    {
        AudioSummaryText = result switch
        {
            AudioControlResult.Success => "操作已应用",
            AudioControlResult.SpeakerOffline => "音箱当前离线",
            AudioControlResult.EndpointNotFound => "正在等待音频连接",
            AudioControlResult.UserActionRequired => "请在声音设置中选择音箱",
            _ => "音频操作失败"
        };
    }

    private static string FormatNowPlaying(string? title, string? artist)
    {
        var displayTitle = string.IsNullOrWhiteSpace(title) ? "活动媒体" : title.Trim();
        return string.IsNullOrWhiteSpace(artist) ? displayTitle : $"{displayTitle} · {artist.Trim()}";
    }

    private static Task RunOnUiAsync(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }
        return dispatcher.InvokeAsync(action).Task;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
