namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;

public class XmlTokenizerStopCharacterTests
{
    private static XmlEventRecord[] Parse(string xml)
    {
        var limits = XmlReaderLimits.Default;
        using var parser = new XmlParser(limits, null, null);
        var sink = new RecordingXmlSink(new SpanInterningNameTable(limits.MaxDistinctNames));
        parser.Feed(xml.AsMemory(), true);
        _ = parser.Pump(ref sink);

        return [.. sink.Events];
    }

    [Test]
    [Arguments("<r a=\"x&amp;y\tz\nw\"/>", "x&y z w")]
    [Arguments("<r a='x&amp;y\tz\nw'/>", "x&y z w")]
    [Arguments("<r a=\"it's\"/>", "it's")]
    [Arguments("<r a='say \"hi\"'/>", "say \"hi\"")]
    [Arguments("<r a=\"p]]q\"/>", "p]]q")]
    public async Task AttributeValue_StopsAtEachDelimiter_AndNormalizes(string xml, string expected)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var attribute = Parse(xml).Single(e => e.Kind == XmlEventKind.Attribute);

        await Assert.That(attribute.Text).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<r>a]b&lt;c</r>", "a]b<c")]
    [Arguments("<r><![CDATA[a]b]]c<&]]></r>", "a]b]]c<&")]
    public async Task CharData_StopsAtEachDelimiter(string xml, string expected)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var text = string.Concat(Parse(xml).Where(e => e.Kind == XmlEventKind.Text).Select(e => e.Text));

        await Assert.That(text).IsEqualTo(expected);
    }
}
