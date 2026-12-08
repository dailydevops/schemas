namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Position;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Input.Position;

public class XmlLineTrackerXml11Tests
{
    private static string Normalize(ref XmlLineTracker tracker, string input)
    {
        var destination = new char[input.Length];
        var written = tracker.Normalize(input.AsSpan(), destination);
        return new string(destination, 0, written);
    }

    [Test]
    [Arguments("a\u0085b", "a\nb", 1)]
    [Arguments("a\u2028b", "a\nb", 1)]
    [Arguments("a\r\u0085b", "a\nb", 2)]
    [Arguments("a\r\nb", "a\nb", 2)]
    [Arguments("a\rb", "a\nb", 1)]
    [Arguments("a\u0085\u2028b", "a\n\nb", 1)]
    public async Task Normalize_Xml11LineEnds_AreOneLineEndEach(string input, string expected, int lines)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(expected);
        var tracker = new XmlLineTracker { Xml11 = true };

        var result = Normalize(ref tracker, input);

        await Assert.That(result).IsEqualTo(expected);
        await Assert.That(tracker.Position.Line).IsEqualTo(expected.Split('\n').Length);
        await Assert.That(tracker.Position.Column).IsEqualTo(2);
        await Assert.That(tracker.Position.CharOffset).IsEqualTo(input.Length);
        await Assert.That(lines).IsGreaterThan(0);
    }

    [Test]
    public async Task Normalize_CrNelSplitBetweenChunks_CountsOneLineBreak()
    {
        var tracker = new XmlLineTracker { Xml11 = true };

        var result = Normalize(ref tracker, "a\r") + Normalize(ref tracker, "\u0085b");

        await Assert.That(result).IsEqualTo("a\nb");
        await Assert.That(tracker.Position.Line).IsEqualTo(2);
        await Assert.That(tracker.Position.Column).IsEqualTo(2);
        await Assert.That(tracker.Position.CharOffset).IsEqualTo(4);
    }

    [Test]
    [Arguments("a\u0085b")]
    [Arguments("a\u2028b")]
    public async Task Normalize_Xml10_KeepsNelAndLineSeparator(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var tracker = new XmlLineTracker();

        var result = Normalize(ref tracker, input);

        await Assert.That(result).IsEqualTo(input);
        await Assert.That(tracker.Position.Line).IsEqualTo(1);
        await Assert.That(tracker.Position.Column).IsEqualTo(4);
    }
}
