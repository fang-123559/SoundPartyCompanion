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
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<EqualizerBand> Bands { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public AsyncRelayCommand ResetCommand { get; }
    public bool CanEdit => IsOpen && !_busy && _state.Availability == SpeakerEqualizerAvailability.Ready;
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

    public string Status => _busy ? "正在读取或保存均衡器…" : _state.Availability switch
    {
        SpeakerEqualizerAvailability.Ready when Draft != _state.Profile => "有未应用的更改",
        SpeakerEqualizerAvailability.Ready => _state.Profile.Enabled ? "已启用 · 仅此音箱" : "已关闭",
        SpeakerEqualizerAvailability.NoStereoOutput => "等待音箱的立体声输出",
        SpeakerEqualizerAvailability.ApoNotInstalled => "请先安装 Equalizer APO",
        SpeakerEqualizerAvailability.ApoNotEnabledForOutput => "请在 Equalizer APO 中为此音箱启用音频处理",
        SpeakerEqualizerAvailability.ConfigurationReadOnly => "没有写入 Equalizer APO 配置的权限",
        SpeakerEqualizerAvailability.ConfigurationChanged => "配置已在外部更改，请收起并重新打开均衡器",
        _ => "无法读写 Equalizer APO 配置"
    };

    internal void SetEndpoint(AudioEndpointDescriptor? endpoint)
    {
        var changed = !string.Equals(_endpoint?.EndpointId, endpoint?.EndpointId, StringComparison.OrdinalIgnoreCase);
        _endpoint = endpoint;
        if (changed) Refresh();
    }

    private SpeakerEqualizerProfile Draft => new(
        Enabled, Bands[0].Gain, Bands[1].Gain, Bands[2].Gain, Bands[3].Gain, Bands[4].Gain);

    private Task ApplyAsync()
    {
        var draft = Draft;
        var revision = _state.Revision;
        return revision is null ? Task.CompletedTask : RunAsync(endpoint => _controller.Apply(endpoint, draft, revision));
    }

    private Task ResetAsync()
    {
        foreach (var band in Bands) band.Gain = 0;
        return Task.CompletedTask;
    }

    private void Refresh()
    {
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

    private async Task RunAsync(Func<AudioEndpointDescriptor, SpeakerEqualizerState> operation)
    {
        if (_endpoint is not { } endpoint) return;
        var version = ++_operation;
        _busy = true;
        NotifyControls();
        var result = await Task.Run(() => operation(endpoint));
        if (version != _operation) return;
        _state = result;
        Enabled = result.Profile.Enabled;
        var gains = result.Profile.Gains;
        for (var index = 0; index < gains.Count; index++) Bands[index].Gain = gains[index];
        _busy = false;
        NotifyControls();
    }

    private void NotifyControls()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(Status));
        ApplyCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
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
