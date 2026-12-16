using SoundPartyCompanion.Core.Audio;
using SoundPartyCompanion.Windows.Audio;
using Xunit;

namespace SoundPartyCompanion.Tests;

public sealed class EqualizerApoSetupTests
{
    private static readonly Guid Endpoint = Guid.Parse("12345678-1234-1234-1234-123456789abc");

    [Theory]
    [InlineData(0, SpeakerEqualizerAvailability.Ready, null, null)]
    [InlineData(2, SpeakerEqualizerAvailability.SetupCancelled, null, null)]
    [InlineData(8, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.RestartRequired, null)]
    [InlineData(10, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.Installer, 10)]
    [InlineData(20, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.StereoUnavailable, null)]
    [InlineData(21, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.UnsupportedSpeakerName, null)]
    [InlineData(24, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.RuntimeDownload, null)]
    [InlineData(27, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.EndpointBinding, null)]
    [InlineData(28, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.AudioRestart, null)]
    [InlineData(29, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.EndpointRollback, null)]
    [InlineData(99, SpeakerEqualizerAvailability.SetupFailed, SpeakerEqualizerSetupFailure.Installer, 99)]
    public void SetupInterpretsKnownExitCodesAndPreservesUnknownCodes(
        int exitCode, SpeakerEqualizerAvailability availability, SpeakerEqualizerSetupFailure? failure, int? reportedCode)
    {
        var result = EqualizerApoSetup.FromExitCode(exitCode);

        Assert.Equal(availability, result.Availability);
        Assert.Equal(failure, result.SetupFailure);
        Assert.Equal(reportedCode, result.SetupExitCode);
    }

    [Fact]
    public void SetupUsesOneElevatedProcessWithOnlyTheSelectedEndpoint()
    {
        const string path = @"E:\Example App\equalizer-apo\SoundPartyCompanion.EqualizerSetup.exe";
        var start = EqualizerApoSetup.CreateStartInfo(path, Endpoint);

        Assert.Equal(path, start.FileName);
        Assert.True(start.UseShellExecute);
        Assert.Equal("runas", start.Verb);
        Assert.Equal(Environment.SystemDirectory, start.WorkingDirectory);
        Assert.Equal(
            ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", $"/SPCENDPOINT={Endpoint:B}"],
            start.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData(AudioEndpointDirection.Render, SpeakerAudioEndpointKind.A2dpRender, true, "{0.0.0.00000000}.", true)]
    [InlineData(AudioEndpointDirection.Render, SpeakerAudioEndpointKind.A2dpRender, false, "{0.0.0.00000000}.", false)]
    [InlineData(AudioEndpointDirection.Render, SpeakerAudioEndpointKind.HandsFreeRender, true, "{0.0.0.00000000}.", false)]
    [InlineData(AudioEndpointDirection.Capture, SpeakerAudioEndpointKind.HandsFreeCapture, true, "{0.0.1.00000000}.", false)]
    [InlineData(AudioEndpointDirection.Render, SpeakerAudioEndpointKind.A2dpRender, true, "{0.0.1.00000000}.", false)]
    public void OnlyActiveStereoRenderIdsCanBePassedToSetup(
        AudioEndpointDirection direction, SpeakerAudioEndpointKind kind, bool active, string prefix, bool expected)
    {
        var endpoint = new AudioEndpointDescriptor(prefix + Endpoint.ToString("B"), "Xiaomi", direction, kind, active, false);

        Assert.Equal(expected, EqualizerApoController.TryGetEndpointId(endpoint, out var parsed));
        if (expected) Assert.Equal(Endpoint, parsed);
    }

    [Fact]
    public void RefusesAnEndpointIdWithAdditionalArguments()
    {
        var endpoint = new AudioEndpointDescriptor(
            "{0.0.0.00000000}." + Endpoint.ToString("B") + " /DIR=unexpected",
            "Xiaomi", AudioEndpointDirection.Render, SpeakerAudioEndpointKind.A2dpRender, true, true);

        Assert.False(EqualizerApoController.TryGetEndpointId(endpoint, out _));
    }
}
