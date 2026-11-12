namespace SoundPartyCompanion.Core.Audio;

public sealed record SpeakerEqualizerProfile(
    bool Enabled, int Hz63, int Hz250, int Hz1000, int Hz4000, int Hz12000)
{
    public const int MinimumGain = -12;
    public const int MaximumGain = 12;

    public static IReadOnlyList<int> Frequencies { get; } = Array.AsReadOnly(new[] { 63, 250, 1000, 4000, 12000 });
    public static SpeakerEqualizerProfile Flat { get; } = new(false, 0, 0, 0, 0, 0);

    public IReadOnlyList<int> Gains => [Hz63, Hz250, Hz1000, Hz4000, Hz12000];

    public bool IsValid => Gains.All(gain => gain is >= MinimumGain and <= MaximumGain);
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

public sealed record SpeakerEqualizerState(
    SpeakerEqualizerAvailability Availability,
    SpeakerEqualizerProfile Profile,
    string? Revision = null)
{
    public static SpeakerEqualizerState Unavailable(SpeakerEqualizerAvailability availability) =>
        new(availability, SpeakerEqualizerProfile.Flat);
}

public interface ISpeakerEqualizer
{
    SpeakerEqualizerState Read(AudioEndpointDescriptor endpoint);

    SpeakerEqualizerState Apply(AudioEndpointDescriptor endpoint, SpeakerEqualizerProfile profile, string revision);

    SpeakerEqualizerState Enable(AudioEndpointDescriptor endpoint);
}
