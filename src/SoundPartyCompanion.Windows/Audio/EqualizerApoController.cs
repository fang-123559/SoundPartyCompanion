using System.IO;
using System.Security;
using System.Security.Cryptography;
using Microsoft.Win32;
using SoundPartyCompanion.Core.Audio;

namespace SoundPartyCompanion.Windows.Audio;

public sealed class EqualizerApoController : ISpeakerEqualizer
{
    private const string RenderPrefix = "{0.0.0.00000000}.";
    private const string RenderRegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    private const string EffectPropertyPrefix = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},";
    private const string DisableSystemEffects = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";
    private const string ApoPostMixClass = "{ec1cc9ce-faed-4822-828a-82a81a6f018f}";
    private readonly object _gate = new();
    private readonly EqualizerApoSetup _setup = new();

    public SpeakerEqualizerState Read(AudioEndpointDescriptor endpoint) => Access(endpoint, null, null);

    public SpeakerEqualizerState Apply(AudioEndpointDescriptor endpoint, SpeakerEqualizerProfile profile, string revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        return Access(endpoint, profile, revision);
    }

    public SpeakerEqualizerState Enable(AudioEndpointDescriptor endpoint)
    {
        var state = Read(endpoint);
        if (state.Availability is SpeakerEqualizerAvailability.ApoNotInstalled or SpeakerEqualizerAvailability.ApoNotEnabledForOutput)
        {
            if (!TryGetEndpointId(endpoint, out var id))
                return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.NoStereoOutput);

            var result = _setup.Run(id);
            if (result.Availability != SpeakerEqualizerAvailability.Ready)
                return result;

            state = Read(endpoint);
            if (state.Availability is SpeakerEqualizerAvailability.ApoNotInstalled or SpeakerEqualizerAvailability.ApoNotEnabledForOutput)
                return SpeakerEqualizerState.SetupFailed(SpeakerEqualizerSetupFailure.Verification);
        }

        if (state.Availability != SpeakerEqualizerAvailability.Ready || state.Revision is null)
            return state;
        return Apply(endpoint, state.Profile with { Enabled = true }, state.Revision);
    }

    internal static bool TryGetEndpointId(AudioEndpointDescriptor endpoint, out Guid id)
    {
        id = default;
        return endpoint is { Direction: AudioEndpointDirection.Render, Kind: SpeakerAudioEndpointKind.A2dpRender, IsActive: true } &&
               endpoint.EndpointId.StartsWith(RenderPrefix, StringComparison.Ordinal) &&
               Guid.TryParseExact(endpoint.EndpointId.AsSpan(RenderPrefix.Length), "B", out id);
    }

    private SpeakerEqualizerState Access(
        AudioEndpointDescriptor endpoint, SpeakerEqualizerProfile? profile, string? revision)
    {
        lock (_gate)
        {
            try
            {
                if (!TryGetEndpointId(endpoint, out var id))
                {
                    return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.NoStereoOutput);
                }

                using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var device = machine.OpenSubKey($@"{RenderRegistryPath}\{id:B}");
                if (device?.GetValue("DeviceState") is not int state || (state & 15) != 1)
                    return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.NoStereoOutput);

                using var install = machine.OpenSubKey(@"SOFTWARE\EqualizerAPO");
                if (install?.GetValue("ConfigPath") is not string directory ||
                    !Path.IsPathFullyQualified(directory) || directory.StartsWith(@"\\", StringComparison.Ordinal))
                {
                    return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.ApoNotInstalled);
                }

                using var effects = device.OpenSubKey("FxProperties");
                if (effects is null || effects.GetValue(DisableSystemEffects) is 1 || !HasPostMix(effects))
                    return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.ApoNotEnabledForOutput);

                return AccessConfig(Path.Combine(directory, "config.txt"), id, profile, revision);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException or FormatException)
            {
                return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.ConfigurationUnavailable);
            }
        }
    }

    private static bool HasPostMix(RegistryKey effects) => effects.GetValueNames()
        .Where(name => name.StartsWith(EffectPropertyPrefix, StringComparison.OrdinalIgnoreCase))
        .Any(name => effects.GetValue(name) switch
        {
            string value => value.Equals(ApoPostMixClass, StringComparison.OrdinalIgnoreCase),
            string[] values => values.Contains(ApoPostMixClass, StringComparer.OrdinalIgnoreCase),
            _ => false
        });

    internal static SpeakerEqualizerState AccessConfig(
        string path, Guid endpoint, SpeakerEqualizerProfile? profile, string? expectedRevision)
    {
        var original = File.ReadAllBytes(path);
        var config = EqualizerApoConfig.Parse(original);
        var currentProfile = config.Endpoint == endpoint ? config.Profile : SpeakerEqualizerProfile.Flat;
        var revision = Convert.ToHexString(SHA256.HashData(original));
        var ready = new SpeakerEqualizerState(SpeakerEqualizerAvailability.Ready, currentProfile, revision);
        var temporary = path + ".sound-party-companion-eq.tmp";
        var ownsTemporary = false;
        try
        {
            using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
            if (profile is null) return ready;
            if (revision != expectedRevision) return ready with { Availability = SpeakerEqualizerAvailability.ConfigurationChanged };
            if (profile == currentProfile) return ready;

            var updated = config.Write(endpoint, profile);
            using (var file = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsTemporary = true;
                file.Write(updated);
                file.Flush(flushToDisk: true);
            }
            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
                return ready with { Availability = SpeakerEqualizerAvailability.ConfigurationChanged };

            File.Replace(temporary, path, destinationBackupFileName: null);
            ownsTemporary = false;
            return new SpeakerEqualizerState(
                SpeakerEqualizerAvailability.Ready, profile, Convert.ToHexString(SHA256.HashData(updated)));
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException)
        {
            return ready with { Availability = SpeakerEqualizerAvailability.ConfigurationReadOnly };
        }
        finally
        {
            if (ownsTemporary) File.Delete(temporary);
        }
    }
}
