using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using SoundPartyCompanion.Core.Audio;

namespace SoundPartyCompanion.Windows.Audio;

internal sealed class EqualizerApoSetup
{
    internal const string SetupFileName = "SoundPartyCompanion.EqualizerSetup.exe";
    private const int ErrorAccessDenied = 5;
    private const int ErrorCancelled = 1223;

    public SpeakerEqualizerState Run(Guid endpoint)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "equalizer-apo", SetupFileName);
        if (!File.Exists(path))
            return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.SetupNotBundled);

        try
        {
            using var process = Process.Start(CreateStartInfo(path, endpoint));
            if (process is null) return SpeakerEqualizerState.SetupFailed(SpeakerEqualizerSetupFailure.Launch);
            process.WaitForExit();
            return FromExitCode(process.ExitCode);
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ErrorCancelled)
        {
            return SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.SetupCancelled);
        }
        catch (Win32Exception exception)
        {
            return SpeakerEqualizerState.SetupFailed(exception.NativeErrorCode == ErrorAccessDenied
                ? SpeakerEqualizerSetupFailure.AccessDenied
                : SpeakerEqualizerSetupFailure.Launch);
        }
    }

    internal static SpeakerEqualizerState FromExitCode(int exitCode) => exitCode switch
    {
        0 => SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.Ready),
        2 => SpeakerEqualizerState.Unavailable(SpeakerEqualizerAvailability.SetupCancelled),
        8 => SpeakerEqualizerState.SetupFailed(SpeakerEqualizerSetupFailure.RestartRequired),
        >= 20 when Enum.IsDefined(typeof(SpeakerEqualizerSetupFailure), exitCode) =>
            SpeakerEqualizerState.SetupFailed((SpeakerEqualizerSetupFailure)exitCode),
        _ => SpeakerEqualizerState.SetupFailed(SpeakerEqualizerSetupFailure.Installer, exitCode)
    };

    internal static ProcessStartInfo CreateStartInfo(string path, Guid endpoint)
    {
        var start = new ProcessStartInfo(path)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Environment.SystemDirectory
        };
        start.ArgumentList.Add("/VERYSILENT");
        start.ArgumentList.Add("/SUPPRESSMSGBOXES");
        start.ArgumentList.Add("/NORESTART");
        start.ArgumentList.Add("/SPCENDPOINT=" + endpoint.ToString("B"));
        return start;
    }
}
