using System.Text;
using SoundPartyCompanion.Core.Audio;
using SoundPartyCompanion.Windows.Audio;
using Xunit;

namespace SoundPartyCompanion.Tests;

public sealed class EqualizerApoConfigTests
{
    private static readonly Guid Endpoint = Guid.Parse("12345678-1234-1234-1234-123456789abc");
    private static readonly Guid OtherEndpoint = Guid.Parse("12345678-1234-1234-1234-123456789abd");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyingTwicePreservesUnmanagedBytesAndBindsToOneEndpoint(bool hasBom)
    {
        byte[] original = [.. Encoding.UTF8.GetBytes("# 我的原配置\nInclude: example.txt\r\n"), 0xFF];
        byte[] input = hasBom ? [.. Encoding.UTF8.Preamble, .. original] : original;
        var profile = SpeakerEqualizerProfile.Flat with { Enabled = true, Hz63 = 3, Hz250 = -4, Hz4000 = 2 };

        var first = EqualizerApoConfig.Parse(input).Write(Endpoint, profile);
        var parsed = EqualizerApoConfig.Parse(first);
        var second = parsed.Write(OtherEndpoint, profile with { Hz250 = -8 });
        var commands = Encoding.Latin1.GetString(second);

        Assert.Equal(Endpoint, parsed.Endpoint);
        Assert.Equal(profile, parsed.Profile);
        Assert.Equal(hasBom, second.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.True(second.AsSpan().EndsWith(original));
        Assert.DoesNotContain($"Device: {Endpoint:B}", commands);
        Assert.Contains($"Device: {OtherEndpoint:B}\r\nPreamp: -5 dB", commands);
        Assert.Contains("Filter: ON PK Fc 250 Hz Gain -8 dB Q 1.4", commands);
        Assert.DoesNotContain("Fc 1000 Hz", commands);
        Assert.Contains("Device: all\r\n# End Sound Party Companion EQ\r\n", commands);
    }

    [Fact]
    public void DisablingPreservesBandSettingsAndRemovesAllManagedProcessing()
    {
        var enabled = SpeakerEqualizerProfile.Flat with
            { Enabled = true, Hz63 = 1, Hz250 = -2, Hz1000 = 3, Hz4000 = -4, Hz12000 = 5, Hz8000 = 6 };
        var initial = EqualizerApoConfig.Parse("Preamp: -3 dB\n"u8.ToArray()).Write(Endpoint, enabled);
        var disabled = enabled with { Enabled = false };
        var next = EqualizerApoConfig.Parse(initial).Write(Endpoint, disabled);

        Assert.Equal(disabled, EqualizerApoConfig.Parse(next).Profile);
        Assert.DoesNotContain("Device:", Encoding.ASCII.GetString(next));
        Assert.DoesNotContain("Filter:", Encoding.ASCII.GetString(next));
        Assert.EndsWith("Preamp: -3 dB\n", Encoding.ASCII.GetString(next));
    }

    [Fact]
    public void EnabledFlatProfileDoesNotAddProcessing()
    {
        var profile = SpeakerEqualizerProfile.Flat with { Enabled = true };
        var bytes = EqualizerApoConfig.Parse([]).Write(Endpoint, profile);

        Assert.Equal(profile, EqualizerApoConfig.Parse(bytes).Profile);
        Assert.DoesNotContain("Filter:", Encoding.ASCII.GetString(bytes));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadsFiveBandSettingsAndMigratesThemWithoutChangingTheFilters(bool enabled)
    {
        var state = enabled ? "on" : "off";
        const string marker = "# End Sound Party Companion EQ\r\n";
        var filters = enabled
            ? $"Device: {Endpoint:B}\r\nPreamp: -10 dB\r\n" +
              "Filter: ON PK Fc 63 Hz Gain 1 dB Q 1.4\r\n" +
              "Filter: ON PK Fc 250 Hz Gain -2 dB Q 1.4\r\n" +
              "Filter: ON PK Fc 1000 Hz Gain 3 dB Q 1.4\r\n" +
              "Filter: ON PK Fc 4000 Hz Gain -4 dB Q 1.4\r\n" +
              "Filter: ON PK Fc 12000 Hz Gain 6 dB Q 1.4\r\nDevice: all\r\n"
            : string.Empty;
        const string unmanaged = "Include: existing.txt\n";
        var input = Encoding.ASCII.GetBytes(
            $"# Sound Party Companion EQ v1\r\n# profile {Endpoint:B} {state} 1 -2 3 -4 6\r\n" +
            filters + marker + unmanaged);

        var parsed = EqualizerApoConfig.Parse(input);
        var migrated = parsed.Write(Endpoint, parsed.Profile);

        Assert.Equal(Endpoint, parsed.Endpoint);
        Assert.Equal(enabled, parsed.Profile.Enabled);
        Assert.Equal(new[] { 0, 1, 0, -2, 0, 3, 0, -4, 0, 6 }, parsed.Profile.Gains);
        Assert.Equal(parsed.Profile, EqualizerApoConfig.Parse(migrated).Profile);
        Assert.Equal(
            $"# Sound Party Companion EQ v2\r\n# profile {Endpoint:B} {state} 0 1 0 -2 0 3 0 -4 0 6\r\n" +
            filters + marker + unmanaged,
            Encoding.ASCII.GetString(migrated));
    }

    [Fact]
    public void RendersAndReadsEachOfTheTenBandsAtTheCorrectFrequency()
    {
        int[] frequencies = [31, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 12000];
        var profile = SpeakerEqualizerProfile.FromGains(true, [-1, -2, -3, -4, -5, 6, 7, 8, 9, 10]);
        var bytes = EqualizerApoConfig.Parse([]).Write(Endpoint, profile);
        var commands = Encoding.ASCII.GetString(bytes);

        Assert.Equal(frequencies, SpeakerEqualizerProfile.Frequencies);
        Assert.Equal(profile, EqualizerApoConfig.Parse(bytes).Profile);
        Assert.Contains("Preamp: -40 dB\r\n", commands);
        for (var index = 0; index < frequencies.Length; index++)
        {
            Assert.Contains($"Filter: ON PK Fc {frequencies[index]} Hz Gain {profile.Gains[index]} dB Q 1.4\r\n",
                commands);
        }
    }

    [Theory]
    [InlineData("# Sound Party Companion EQ v1\r\n")]
    [InlineData("# Sound Party Companion EQ v2\r\n")]
    [InlineData("Preamp: -3 dB\r\n# Sound Party Companion EQ v1\r\n")]
    public void RejectsIncompleteOrMisplacedManagedBlock(string config) =>
        Assert.Throws<FormatException>(() => EqualizerApoConfig.Parse(Encoding.UTF8.GetBytes(config)));

    [Fact]
    public void RejectsEditedManagedFilters()
    {
        var profile = SpeakerEqualizerProfile.Flat with { Enabled = true, Hz1000 = -12 };
        var bytes = EqualizerApoConfig.Parse([]).Write(Endpoint, profile);
        var modified = Encoding.ASCII.GetString(bytes).Replace("Gain -12", "Gain +12", StringComparison.Ordinal);

        Assert.Throws<FormatException>(() => EqualizerApoConfig.Parse(Encoding.ASCII.GetBytes(modified)));
    }

    [Fact]
    public void RejectsUnsupportedEncodingAndOutOfRangeGain()
    {
        Assert.Throws<FormatException>(() => EqualizerApoConfig.Parse(Encoding.Unicode.GetBytes("Preamp: -3 dB")));
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerApoConfig.Parse([])
            .Write(Endpoint, SpeakerEqualizerProfile.Flat with { Hz63 = 13 }));
    }

    [Fact]
    public void AppliesAtomicallyAndRejectsAStaleRevisionAfterAnExternalEdit()
    {
        var directory = Directory.CreateTempSubdirectory("sound-party-eq-");
        var path = Path.Combine(directory.FullName, "config.txt");
        try
        {
            File.WriteAllText(path, "Include: example.txt\r\n");
            var initial = EqualizerApoController.AccessConfig(path, Endpoint, null, null);
            var profile = SpeakerEqualizerProfile.Flat with { Enabled = true, Hz1000 = -12 };
            var applied = EqualizerApoController.AccessConfig(path, Endpoint, profile, initial.Revision);
            var readback = EqualizerApoController.AccessConfig(path, Endpoint, null, null);

            Assert.Equal(SpeakerEqualizerAvailability.Ready, applied.Availability);
            Assert.Equal(applied, readback);
            Assert.Equal(profile, readback.Profile);
            Assert.Single(directory.GetFiles());

            File.AppendAllText(path, "# External edit\r\n");
            var edited = File.ReadAllBytes(path);
            var rejected = EqualizerApoController.AccessConfig(path, Endpoint, SpeakerEqualizerProfile.Flat, applied.Revision);

            Assert.Equal(SpeakerEqualizerAvailability.ConfigurationChanged, rejected.Availability);
            Assert.Equal(edited, File.ReadAllBytes(path));
            Assert.Single(directory.GetFiles());
        }
        finally
        {
            File.Delete(path + ".sound-party-companion-eq.tmp");
            File.Delete(path);
            directory.Delete();
        }
    }
}
