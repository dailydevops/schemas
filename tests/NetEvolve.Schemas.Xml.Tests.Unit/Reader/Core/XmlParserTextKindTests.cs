namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;

public class XmlParserTextKindTests
{
    private static List<(string Text, XmlTextKind Kind)> TextEvents(string xml)
    {
        var limits = XmlReaderLimits.Default;
        using var parser = new XmlParser(limits, null, null);
        var sink = new RecordingXmlSink(new SpanInterningNameTable(limits.MaxDistinctNames));
        parser.Feed(xml.AsMemory(), true);
        _ = parser.Pump(ref sink);

        return [.. sink.Events.Where(e => e.Kind == XmlEventKind.Text).Select(e => (e.Text!, e.TextKind))];
    }

    [Test]
    [Arguments("<r>\n</r>")]
    [Arguments("<r>\r\n</r>")]
    [Arguments("<r>\r</r>")]
    public async Task LineBreak_InElementContent_IsReportedAsLineBreak(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var events = TextEvents(xml);

        await Assert.That(events.Count).IsEqualTo(1);
        await Assert.That(events[0].Text).IsEqualTo("\n");
        await Assert.That(events[0].Kind).IsEqualTo(XmlTextKind.LineBreak);
    }

    [Test]
    public async Task CharacterReferenceToALineFeed_IsReportedAsReference()
    {
        var events = TextEvents("<r>&#10;</r>");

        await Assert.That(events.Count).IsEqualTo(1);
        await Assert.That(events[0].Text).IsEqualTo("\n");
        await Assert.That(events[0].Kind).IsEqualTo(XmlTextKind.Reference);
    }
}
