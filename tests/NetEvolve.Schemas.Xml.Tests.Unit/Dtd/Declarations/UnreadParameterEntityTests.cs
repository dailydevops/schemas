namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

using System.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>Section 5.1: after a parameter-entity reference that is not read, entity and attribute-list declarations are not processed unless the document is standalone.</summary>
public class UnreadParameterEntityTests
{
    private const string Subset =
        "<!ENTITY % x SYSTEM \"x.ent\">%x;<!ENTITY e \"v\"><!ENTITY % p \"q\"><!ATTLIST d a CDATA \"z\"><!ELEMENT d ANY><!NOTATION n SYSTEM \"s\">";

    private static (XmlReadStatus Status, string Text, string[] Attributes) Read(string xml)
    {
        var options = XmlReaderOptions.Default.WithDtdProcessing(true);
        using var reader = XmlPipelineReader.Create(xml.AsSpan(), options);
        var sink = new RecordingXmlSink(new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames));
        var status = reader.Pump(ref sink);
        var text = string.Concat(sink.Events.Where(e => e.Kind == XmlEventKind.Text).Select(e => e.Text));
        var attributes = sink
            .Events.Where(e => e.Kind == XmlEventKind.Attribute)
            .Select(e => e.Text ?? string.Empty)
            .ToArray();

        return (status, text, attributes);
    }

    private static string Model(bool standalone)
    {
        var info = new XmlDoctypeInfo("d".AsSpan(), default, default, Subset.AsSpan());
        var error = DtdSubsetParser.Parse(
            in info,
            XmlReaderLimits.Default,
            null,
            null,
            Xml.Text.CharClasses.NameEdition.Xml10FifthEdition,
            out var declarations,
            standalone: standalone
        );

        return error is null ? DtdHarness.Dump(declarations!) : "<error>";
    }

    [Test]
    public async Task Reader_DeclarationsAfterAnUnreadReference_AreIgnored()
    {
        var (status, text, attributes) = Read(
            "<!DOCTYPE d [<!ENTITY % x SYSTEM \"x.ent\">%x;<!ENTITY e \"v\"><!ATTLIST d a CDATA \"z\">]><d>&e;</d>"
        );

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(text).IsEqualTo(string.Empty);
        await Assert.That(attributes).IsEmpty();
    }

    [Test]
    public async Task Reader_DeclarationsAfterAnUnreadReference_AreProcessedWhenStandalone()
    {
        var (status, text, attributes) = Read(
            "<?xml version=\"1.0\" standalone=\"yes\"?><!DOCTYPE d [<!ENTITY % x SYSTEM \"x.ent\">%x;<!ENTITY e \"v\"><!ATTLIST d a CDATA \"z\">]><d>&e;</d>"
        );

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(text).IsEqualTo("v");
        await Assert.That(attributes).Contains("z");
    }

    [Test]
    public async Task Reader_DeclarationsBeforeAnUnreadReference_AreProcessed()
    {
        var (_, text, attributes) = Read(
            "<!DOCTYPE d [<!ENTITY e \"v\"><!ATTLIST d a CDATA \"z\"><!ENTITY % x SYSTEM \"x.ent\">%x;]><d>&e;</d>"
        );

        await Assert.That(text).IsEqualTo("v");
        await Assert.That(attributes).Contains("z");
    }

    [Test]
    public async Task Model_AfterAnUnreadReference_KeepsElementsAndNotationsButNotEntitiesOrAttributes() =>
        await Assert.That(Model(standalone: false)).IsEqualTo("E:d:ANY|PE:x - x.ent|N:n - s");

    [Test]
    public async Task Model_Standalone_KeepsEveryDeclaration() =>
        await Assert
            .That(Model(standalone: true))
            .IsEqualTo("E:d:ANY|A:d/a:CDATA:\"z\"|GE:e=\"v\"|PE:p=\"q\"|PE:x - x.ent|N:n - s");

    [Test]
    public async Task Model_IgnoredDeclarationsAreStillCheckedForSyntax()
    {
        var info = new XmlDoctypeInfo(
            "d".AsSpan(),
            default,
            default,
            "<!ENTITY % x SYSTEM \"x.ent\">%x;<!ENTITY e".AsSpan()
        );
        var error = DtdSubsetParser.Parse(in info, XmlReaderLimits.Default, out _);

        await Assert.That(error).IsNotNull();
    }
}
