using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SoundPartyCompanion.App.Infrastructure;
using SoundPartyCompanion.Core.Audio;

namespace SoundPartyCompanion.App.ViewModels;

public sealed class EqualizerViewModel : INotifyPropertyChanged
{
    private readonly ISpeakerEqualizer _controller;
    private AudioEndpointDescriptor? _endpoint;
    private SpeakerEqualizerState _state = SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.NoStereoOutput);
    private bool _isOpen;
    private bool _busy;
    private bool _setupInProgress;
    private string _busyMessage = string.Empty;
    private bool _enabled;
    private int _operation;

    public EqualizerViewModel(ISpeakerEqualizer controller)
    {
        _controller = controller;
        Bands = new ReadOnlyCollection<EqualizerBand>(
            SpeakerEqualizerProfile.Frequencies.Select(frequency => new EqualizerBand(frequency)).ToList());
        foreach (var band in Bands) band.PropertyChanged += (_, _) => NotifyControls();
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, () => CanEdit && Draft != _state.Profile);
        ResetCommand = new AsyncRelayCommand(ResetAsync, () => CanEdit);
        BassBoostCommand = new AsyncRelayCommand(() => SelectPresetAsync(SpeakerEqualizerProfile.BassBoost), () => CanEdit);
        VocalClarityCommand = new AsyncRelayCommand(() => SelectPresetAsync(SpeakerEqualizerProfile.VocalClarity), () => CanEdit);
        EnableSetupCommand = new AsyncRelayCommand(
            EnableSetupAsync,
            () => IsOpen && !_busy && _endpoint is not null && NeedsSetup);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<EqualizerBand> Bands { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public AsyncRelayCommand ResetCommand { get; }
    public AsyncRelayCommand BassBoostCommand { get; }
    public AsyncRelayCommand VocalClarityCommand { get; }
    public AsyncRelayCommand EnableSetupCommand { get; }
    public bool CanEdit => IsOpen && !_busy && _state.Availability == SpeakerEqualizerAvailability.Ready;
    public bool NeedsSetup => _state.Availability is
        SpeakerEqualizerAvailability.ApoNotInstalled or
        SpeakerEqualizerAvailability.ApoNotEnabledForOutput or
        SpeakerEqualizerAvailability.SetupCancelled or
        SpeakerEqualizerAvailability.SetupFailed;
    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (_isOpen == value) return;
            _isOpen = value;
            OnPropertyChanged();
            Refresh();
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            OnPropertyChanged();
            NotifyControls();
        }
    }

    public string Status => _busy ? _busyMessage : _state.Availability switch
    {
        SpeakerEqualizerAvailability.Ready when Draft != _state.Profile => "有未应用的更改",
        SpeakerEqualizerAvailability.Ready => _state.Profile.Enabled ? "已启用 · 仅此音箱" : "已关闭",
        SpeakerEqualizerAvailability.NoStereoOutput => "等待音箱的立体声输出",
        SpeakerEqualizerAvailability.ApoNotInstalled => "首次启用需要安装 Equalizer APO",
        SpeakerEqualizerAvailability.ApoNotEnabledForOutput => "首次启用需要为音箱配置音频处理",
        SpeakerEqualizerAvailability.SetupCancelled => "已取消授权，可以再次启用",
        SpeakerEqualizerAvailability.SetupFailed => SetupFailureMessage,
        SpeakerEqualizerAvailability.SetupNotBundled => "请用带均衡器的组件安装包安装后再启用",
        SpeakerEqualizerAvailability.ConfigurationReadOnly => "没有写入 Equalizer APO 配置的权限",
        SpeakerEqualizerAvailability.ConfigurationChanged => "配置已在外部更改，请收起并重新打开均衡器",
        _ => "无法读写 Equalizer APO 配置"
    };

    private string SetupFailureMessage => _state.SetupFailure switch
    {
        SpeakerEqualizerSetupFailure.Launch => "无法启动内置的均衡器安装程序，请重新安装组件",
        SpeakerEqualizerSetupFailure.AccessDenied => "Windows 拒绝启动均衡器安装程序，请检查管理员权限",
        SpeakerEqualizerSetupFailure.RestartRequired => "Windows 需要重启才能继续设置均衡器",
        SpeakerEqualizerSetupFailure.StereoUnavailable => "找不到可用的小米音箱立体声输出，请重连音箱后重试",
        SpeakerEqualizerSetupFailure.UnsupportedSpeakerName => "均衡器安装程序无法识别立体声设备名称",
        SpeakerEqualizerSetupFailure.InvalidInstallDirectory => "均衡器安装目录与预期位置不一致",
        SpeakerEqualizerSetupFailure.IncompleteApo => "已有 Equalizer APO 安装不完整，缺少配置文件或音频处理模块",
        SpeakerEqualizerSetupFailure.RuntimeDownload => "无法下载或校验 Microsoft Visual C++ 运行库，请检查网络后重试",
        SpeakerEqualizerSetupFailure.RuntimeInstall => "Microsoft Visual C++ 运行库安装失败",
        SpeakerEqualizerSetupFailure.ApoRegistration => "Equalizer APO 无法注册到 Windows 音频系统",
        SpeakerEqualizerSetupFailure.EndpointBinding => "无法将 Equalizer APO 绑定到音箱的立体声输出",
        SpeakerEqualizerSetupFailure.AudioRestart => "Windows 音频服务重启失败，请重启电脑后重试",
        SpeakerEqualizerSetupFailure.EndpointRollback => "音箱音效绑定失败，原配置未能完全恢复，请反馈此提示",
        SpeakerEqualizerSetupFailure.Verification => "安装结束后未检测到可用的 APO 绑定",
        _ when _state.SetupExitCode is { } code => $"均衡器安装程序未完成（退出代码 {code}）",
        _ => "均衡器安装程序未完成"
    };

    internal void SetEndpoint(AudioEndpointDescriptor? endpoint)
    {
        var changed = !string.Equals(_endpoint?.EndpointId, endpoint?.EndpointId, StringComparison.OrdinalIgnoreCase);
        _endpoint = endpoint;
        if (changed) Refresh();
    }

    private SpeakerEqualizerProfile Draft =>
        SpeakerEqualizerProfile.FromGains(Enabled, Bands.Select(band => band.Gain).ToArray());

    private Task ApplyAsync()
    {
        var draft = Draft;
        var revision = _state.Revision;
        return revision is null ? Task.CompletedTask : RunAsync(endpoint => _controller.Apply(endpoint, draft, revision));
    }

    private Task ResetAsync() => SelectPresetAsync(SpeakerEqualizerProfile.Flat with { Enabled = Enabled });

    private Task SelectPresetAsync(SpeakerEqualizerProfile profile)
    {
        LoadDraft(profile);
        return Task.CompletedTask;
    }

    private async Task EnableSetupAsync()
    {
        var startingId = _endpoint?.EndpointId;
        _setupInProgress = true;
        try
        {
            await RunAsync(_controller.Enable, "正在准备均衡器，Windows 可能会请求授权…");
        }
        finally
        {
            _setupInProgress = false;
            var endpointChanged = !string.Equals(startingId, _endpoint?.EndpointId, StringComparison.OrdinalIgnoreCase);
            var showFailureWhileDisconnected =
                _endpoint is null && _state.Availability == SpeakerEqualizerAvailability.SetupFailed;
            if (!IsOpen || (endpointChanged && !showFailureWhileDisconnected))
                Refresh();
        }
    }

    private void Refresh()
    {
        // Windows Audio can briefly remove the endpoint while the setup process restarts it.
        if (_setupInProgress) return;
        if (IsOpen && _endpoint is not null)
        {
            _ = RunAsync(_controller.Read);
            return;
        }

        ++_operation;
        _busy = false;
        _state = SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.NoStereoOutput);
        NotifyControls();
    }

    private async Task RunAsync(
        Func<AudioEndpointDescriptor, SpeakerEqualizerState> operation,
        string busyMessage = "正在读取或保存均衡器…")
    {
        if (_endpoint is not { } endpoint) return;
        var version = ++_operation;
        _busy = true;
        _busyMessage = busyMessage;
        NotifyControls();
        var result = await Task.Run(() => operation(endpoint));
        if (version != _operation) return;
        _state = result;
        LoadDraft(result.Profile);
        _busy = false;
        NotifyControls();
    }

    private void LoadDraft(SpeakerEqualizerProfile profile)
    {
        Enabled = profile.Enabled;
        var gains = profile.Gains;
        for (var index = 0; index < gains.Count; index++) Bands[index].Gain = gains[index];
    }

    private void NotifyControls()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(NeedsSetup));
        OnPropertyChanged(nameof(Status));
        ApplyCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        BassBoostCommand.NotifyCanExecuteChanged();
        VocalClarityCommand.NotifyCanExecuteChanged();
        EnableSetupCommand.NotifyCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public sealed class EqualizerBand(int frequency) : INotifyPropertyChanged
    {
        private int _gain;
        public event PropertyChangedEventHandler? PropertyChanged;

        public string Label => frequency >= 1000 ? FormattableString.Invariant($"{frequency / 1000} kHz") : $"{frequency} Hz";

        public int Gain
        {
            get => _gain;
            set
            {
                var gain = Math.Clamp(value, SpeakerEqualizerProfile.MinimumGain, SpeakerEqualizerProfile.MaximumGain);
                if (_gain == gain) return;
                _gain = gain;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Gain)));
            }
        }
    }
}
