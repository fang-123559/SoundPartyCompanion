using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using SoundPartyCompanion.Core.Audio;

[assembly: InternalsVisibleTo("SoundPartyCompanion.Tests")]

namespace SoundPartyCompanion.Windows.Audio;

internal sealed class EqualizerApoConfig
{
    private const string LegacyStart = "# Sound Party Companion EQ v1\r\n";
    private const string Start = "# Sound Party Companion EQ v2\r\n";
    private const string End = "# End Sound Party Companion EQ\r\n";
    private const string Marker = "Sound Party Companion EQ";
    private static readonly int[] LegacyBandIndices = [1, 3, 5, 7, 9];
    private static readonly int[] BandIndices = Enumerable.Range(0, SpeakerEqualizerProfile.Frequencies.Count).ToArray();

    private readonly bool _hasBom;
    private readonly string _remainder;

    private EqualizerApoConfig(bool hasBom, string remainder, Guid? endpoint, SpeakerEqualizerProfile profile)
    {
        _hasBom = hasBom;
        _remainder = remainder;
        Endpoint = endpoint;
        Profile = profile;
    }

    public Guid? Endpoint { get; }
    public SpeakerEqualizerProfile Profile { get; }

    public static EqualizerApoConfig Parse(byte[] bytes)
    {
        var hasBom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var content = bytes.AsSpan(hasBom ? Encoding.UTF8.Preamble.Length : 0);
        if (content.Contains((byte)0)) throw new FormatException("Unsupported APO configuration encoding.");

        // Latin-1 is a lossless byte mapping here. Only the ASCII block is interpreted or replaced.
        var text = Encoding.Latin1.GetString(content);
        var isLegacy = text.StartsWith(LegacyStart, StringComparison.Ordinal);
        if (!isLegacy && !text.StartsWith(Start, StringComparison.Ordinal))
        {
            if (text.Contains(Marker, StringComparison.Ordinal)) throw InvalidBlock();
            return new EqualizerApoConfig(hasBom, text, null, SpeakerEqualizerProfile.Flat);
        }

        var start = isLegacy ? LegacyStart : Start;
        var bandIndices = isLegacy ? LegacyBandIndices : BandIndices;
        var end = text.IndexOf(End, start.Length, StringComparison.Ordinal);
        if (end < 0) throw InvalidBlock();
        var length = end + End.Length;
        var remainder = text[length..];
        var metadata = text[start.Length..end].Split("\r\n", 2)[0].Split(' ');
        if (remainder.Contains(Marker, StringComparison.Ordinal) ||
            metadata.Length != 4 + bandIndices.Length || metadata[0] != "#" || metadata[1] != "profile" ||
            !Guid.TryParseExact(metadata[2], "B", out var endpoint) ||
            metadata[3] is not ("on" or "off"))
        {
            throw InvalidBlock();
        }

        var gains = new int[SpeakerEqualizerProfile.Frequencies.Count];
        for (var index = 0; index < bandIndices.Length; index++)
        {
            if (!int.TryParse(metadata[index + 4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
                    out gains[bandIndices[index]]))
                throw InvalidBlock();
        }

        var profile = SpeakerEqualizerProfile.FromGains(metadata[3] == "on", gains);
        if (!profile.IsValid || !text.AsSpan(0, length).SequenceEqual(RenderBlock(endpoint, profile, isLegacy)))
            throw InvalidBlock();
        return new EqualizerApoConfig(hasBom, remainder, endpoint, profile);
    }

    public byte[] Write(Guid endpoint, SpeakerEqualizerProfile profile)
    {
        var content = Encoding.Latin1.GetBytes(RenderBlock(endpoint, profile) + _remainder);
        return _hasBom ? [.. Encoding.UTF8.Preamble, .. content] : content;
    }

    private static string RenderBlock(Guid endpoint, SpeakerEqualizerProfile profile, bool isLegacy = false)
    {
        if (!profile.IsValid) throw new ArgumentOutOfRangeException(nameof(profile));
        var gains = profile.Gains;
        var state = profile.Enabled ? "on" : "off";
        var bandIndices = isLegacy ? LegacyBandIndices : BandIndices;
        var block = new StringBuilder(isLegacy ? LegacyStart : Start);
        block.Append(CultureInfo.InvariantCulture, $"# profile {endpoint:B} {state}");
        foreach (var index in bandIndices) block.Append(CultureInfo.InvariantCulture, $" {gains[index]}");
        block.Append("\r\n");

        if (profile.Enabled && gains.Any(gain => gain != 0))
        {
            block.Append(CultureInfo.InvariantCulture, $"Device: {endpoint:B}\r\n");
            // Bound the combined boost of overlapping filters.
            var headroom = gains.Sum(gain => Math.Max(0, gain));
            if (headroom > 0) block.Append(CultureInfo.InvariantCulture, $"Preamp: {-headroom} dB\r\n");
            foreach (var index in bandIndices)
            {
                if (gains[index] != 0)
                    block.Append(CultureInfo.InvariantCulture,
                        $"Filter: ON PK Fc {SpeakerEqualizerProfile.Frequencies[index]} Hz Gain {gains[index]} dB Q 1.4\r\n");
            }
            block.Append("Device: all\r\n");
        }

        return block.Append(End).ToString();
    }

    private static FormatException InvalidBlock() => new("The managed APO configuration block is invalid.");
}
