namespace SoundPartyCompanion.Core.Audio;

public sealed record SpeakerEqualizerProfile(
    bool Enabled, int Hz31, int Hz63, int Hz125, int Hz250, int Hz500,
    int Hz1000, int Hz2000, int Hz4000, int Hz8000, int Hz12000)
{
    public const int MinimumGain = -12;
    public const int MaximumGain = 12;

    public static IReadOnlyList<int> Frequencies { get; } =
        Array.AsReadOnly(new[] { 31, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 12000 });

    public static SpeakerEqualizerProfile Flat { get; } = new(false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    public static SpeakerEqualizerProfile BassBoost { get; } =
        Flat with { Enabled = true, Hz31 = 1, Hz63 = 3, Hz125 = 2 };
    public static SpeakerEqualizerProfile VocalClarity { get; } =
        Flat with { Enabled = true, Hz31 = -2, Hz63 = -2, Hz125 = -1, Hz250 = -2, Hz500 = -1, Hz2000 = 2, Hz4000 = 2 };

    public IReadOnlyList<int> Gains =>
        [Hz31, Hz63, Hz125, Hz250, Hz500, Hz1000, Hz2000, Hz4000, Hz8000, Hz12000];

    public bool IsValid => Gains.All(gain => gain is >= MinimumGain and <= MaximumGain);

    public static SpeakerEqualizerProfile FromGains(bool enabled, IReadOnlyList<int> gains)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(gains.Count, Frequencies.Count);
        return new(enabled, gains[0], gains[1], gains[2], gains[3], gains[4],
            gains[5], gains[6], gains[7], gains[8], gains[9]);
    }
}

public enum SpeakerEqualizerAvailability
{
    Ready,
    NoStereoOutput,
    ApoNotInstalled,
    ApoNotEnabledForOutput,
    ConfigurationUnavailable,
    ConfigurationReadOnly,
    ConfigurationChanged,
    SetupNotBundled,
    SetupCancelled,
    SetupFailed
}

public enum SpeakerEqualizerSetupFailure
{
    Launch,
    AccessDenied,
    Installer,
    RestartRequired,
    Verification,
    // Custom exit codes of the bundled Inno Setup helper.
    StereoUnavailable = 20,
    UnsupportedSpeakerName = 21,
    InvalidInstallDirectory = 22,
    IncompleteApo = 23,
    RuntimeDownload = 24,
    RuntimeInstall = 25,
    ApoRegistration = 26,
    EndpointBinding = 27,
    AudioRestart = 28,
    EndpointRollback = 29
}

public sealed record SpeakerEqualizerState(
    SpeakerEqualizerAvailability Availability,
    SpeakerEqualizerProfile Profile,
    string? Revision = null)
{
    public SpeakerEqualizerSetupFailure? SetupFailure { get; init; }
    public int? SetupExitCode { get; init; }

    public static SpeakerEqualizerState Unavailable(SpeakerEqualizerAvailability availability) =>
        new(availability, SpeakerEqualizerProfile.Flat);

    public static SpeakerEqualizerState SetupFailed(SpeakerEqualizerSetupFailure reason, int? exitCode = null) =>
        Unavailable(SpeakerEqualizerAvailability.SetupFailed) with { SetupFailure = reason, SetupExitCode = exitCode };
}

public interface ISpeakerEqualizer
{
    SpeakerEqualizerState Read(AudioEndpointDescriptor endpoint);

    SpeakerEqualizerState Apply(AudioEndpointDescriptor endpoint, SpeakerEqualizerProfile profile, string revision);

    SpeakerEqualizerState Enable(AudioEndpointDescriptor endpoint);
}
