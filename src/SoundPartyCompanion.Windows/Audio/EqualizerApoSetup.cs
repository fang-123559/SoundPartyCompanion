using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using SoundPartyCompanion.Core.Audio;

namespace SoundPartyCompanion.Windows.Audio;

internal sealed class EqualizerApoSetup
{
    internal const string SetupFileName = "SoundPartyCompanion.EqualizerSetup.exe";
    private const int ErrorCancelled = 1223;

    public SpeakerEqualizerAvailability Run(Guid endpoint)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "equalizer-apo", SetupFileName);
        if (!File.Exists(path)) return SpeakerEqualizerAvailability.SetupNotBundled;

        try
        {
            using var process = Process.Start(CreateStartInfo(path, endpoint));
            if (process is null) return SpeakerEqualizerAvailability.SetupFailed;
            process.WaitForExit();
            return process.ExitCode == 0
                ? SpeakerEqualizerAvailability.Ready
                : SpeakerEqualizerAvailability.SetupFailed;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ErrorCancelled)
        {
            return SpeakerEqualizerAvailability.SetupCancelled;
        }
        catch (Win32Exception)
        {
            return SpeakerEqualizerAvailability.SetupFailed;
        }
    }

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
