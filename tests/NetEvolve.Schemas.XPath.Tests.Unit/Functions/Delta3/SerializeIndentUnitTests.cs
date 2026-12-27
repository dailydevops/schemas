namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>indent-unit</c> and <c>indent-attributes</c> parameters (Serialization 4.0, draft), read under
/// <see cref="SerializationProfile.V40"/>: the string of one indentation level, and the attributes of an indented element on lines of their own.
/// </summary>
public class SerializeIndentUnitTests
{
    [Test]
    public async Task Xml_IndentUnitTab_IndentsWithTabs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-unit", Str("\\t")));

        await Assert
            .That(Serialize(Root("<a><b><c/></b></a>"), parameters))
            .IsEqualTo("<a>\n\t<b>\n\t\t<c/>\n\t</b>\n</a>");
    }

    [Test]
    public async Task Xml_IndentUnitFourSpaces_IndentsWithFourSpaces(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-unit", Str("    ")));

        await Assert
            .That(Serialize(Root("<a><b><c/></b></a>"), parameters))
            .IsEqualTo("<a>\n    <b>\n        <c/>\n    </b>\n</a>");
    }

    [Test]
    public async Task Xml_IndentUnitEmpty_KeepsTheLineBreaksWithoutIndentation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-unit", Str(string.Empty)));

        await Assert.That(Serialize(Root("<a><b><c/></b></a>"), parameters)).IsEqualTo("<a>\n<b>\n<c/>\n</b>\n</a>");
    }

    [Test]
    public async Task Xml_IndentUnitWithoutIndent_HasNoEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent-unit", Str("\\t")));

        await Assert.That(Serialize(Root("<a><b/></a>"), parameters)).IsEqualTo("<a><b/></a>");
    }

    [Test]
    public async Task Xml_V31Profile_IgnoresIndentUnit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("method", Str("xml")), ("indent", Bool(true)), ("indent-unit", Str("\\t"))),
            SerializationProfile.V31
        );

        await Assert.That(Serialize(Root("<a><b/></a>"), parameters)).IsEqualTo("<a>\n  <b/>\n</a>");
    }

    [Test]
    public async Task Xml_IndentUnitAndLineEnding_UseTheLineEndingForTheBreaks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("indent", Bool(true)),
            ("indent-unit", Str("\\t")),
            ("line-ending", Str("\\r\\n"))
        );

        await Assert.That(Serialize(Root("<a><b/></a>"), parameters)).IsEqualTo("<a>\r\n\t<b/>\r\n</a>");
    }

    [Test]
    public async Task Xhtml_IndentUnitTab_IndentsWithTabs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xhtml")), ("indent", Bool(true)), ("indent-unit", Str("\\t")));

        await Assert
            .That(Serialize(Root("<a><b><c/></b></a>"), parameters))
            .IsEqualTo("<a>\n\t<b>\n\t\t<c/>\n\t</b>\n</a>");
    }

    [Test]
    public async Task Json_IndentUnitTab_IndentsWithTabs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("indent", Bool(true)), ("indent-unit", Str("\\t")));
        var input = Map(("a", Ints(1)), ("b", Ints(2)));

        await Assert.That(Serialize(input, parameters)).IsEqualTo("{\n\t\"a\": 1,\n\t\"b\": 2\n}");
    }

    [Test]
    public async Task Json_IndentUnitEmpty_KeepsTheLineBreaks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("indent", Bool(true)), ("indent-unit", Str(string.Empty)));
        var input = Map(("a", Ints(1)));

        await Assert.That(Serialize(input, parameters)).IsEqualTo("{\n\"a\": 1\n}");
    }

    [Test]
    public async Task Json_JsonLines_IgnoresIndentUnit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("json")),
            ("indent", Bool(true)),
            ("indent-unit", Str("\\t")),
            ("json-lines", Bool(true))
        );

        await Assert.That(Serialize(Map(("a", Ints(1))), parameters)).IsEqualTo("{\"a\": 1}");
    }

    [Test]
    public async Task Json_V31Profile_IgnoresIndentUnit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("method", Str("json")), ("indent", Bool(true)), ("indent-unit", Str("\\t"))),
            SerializationProfile.V31
        );

        await Assert.That(Serialize(Map(("a", Ints(1))), parameters)).IsEqualTo("{\n  \"a\": 1\n}");
    }

    [Test]
    public async Task Xml_IndentAttributes_PutsEveryAttributeOnItsOwnLine(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert
            .That(Serialize(Root("<a x=\"1\" y=\"2\"><b z=\"3\"/><c/></a>"), parameters))
            .IsEqualTo("<a\n  x=\"1\"\n  y=\"2\">\n  <b\n    z=\"3\"/>\n  <c/>\n</a>");
    }

    [Test]
    public async Task Xml_IndentAttributesWithUnit_IndentsTheAttributesOneUnitDeeper(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("indent", Bool(true)),
            ("indent-attributes", Bool(true)),
            ("indent-unit", Str("\\t"))
        );

        await Assert
            .That(Serialize(Root("<a x=\"1\"><b y=\"2\"/></a>"), parameters))
            .IsEqualTo("<a\n\tx=\"1\">\n\t<b\n\t\ty=\"2\"/>\n</a>");
    }

    [Test]
    public async Task Xml_IndentAttributes_ListsTheNamespaceDeclarationsFirst(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert
            .That(Serialize(Root("<p:a xmlns:p=\"urn:x\" x=\"1\"/>"), parameters))
            .IsEqualTo("<p:a\n  xmlns:p=\"urn:x\"\n  x=\"1\"/>");
    }

    [Test]
    public async Task Xml_IndentAttributes_KeepsAValueThatLooksLikeMarkup(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert
            .That(Serialize(Root("<a x=\"&lt;b y=&quot;1&quot;&gt; z\"/>"), parameters))
            .IsEqualTo("<a\n  x=\"&lt;b y=&quot;1&quot;&gt; z\"/>");
    }

    [Test]
    public async Task Xml_IndentAttributesInMixedContent_LeavesTheTagsAlone(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert
            .That(Serialize(Root("<a>text<b x=\"1\"/>more</a>"), parameters))
            .IsEqualTo("<a>text<b x=\"1\"/>more</a>");
    }

    [Test]
    public async Task Xml_IndentAttributesTextWithLookalikeTag_IsNotChanged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("indent", Bool(true)),
            ("indent-attributes", Bool(true)),
            (
                "cdata-section-elements",
                XdmSequence.Create(XdmItem.FromQName(new XdmQName(new XsdQName(string.Empty, "c"), null)))
            )
        );

        await Assert
            .That(Serialize(Root("<a><!-- <b x=\"1\"> --><c>&lt;d y=\"2\"&gt;</c></a>"), parameters))
            .IsEqualTo("<a>\n  <!-- <b x=\"1\"> -->\n  <c><![CDATA[<d y=\"2\">]]></c>\n</a>");
    }

    [Test]
    public async Task Xml_IndentAttributesWithoutIndent_HasNoEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent-attributes", Bool(true)));

        await Assert.That(Serialize(Root("<a x=\"1\" y=\"2\"/>"), parameters)).IsEqualTo("<a x=\"1\" y=\"2\"/>");
    }

    [Test]
    public async Task Xml_IndentAttributesFalse_KeepsTheAttributesOnTheElementLine(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(false)));

        await Assert.That(Serialize(Root("<a x=\"1\" y=\"2\"/>"), parameters)).IsEqualTo("<a x=\"1\" y=\"2\"/>");
    }

    [Test]
    public async Task Xml_V31Profile_IgnoresIndentAttributes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("method", Str("xml")), ("indent", Bool(true)), ("indent-attributes", Bool(true))),
            SerializationProfile.V31
        );

        await Assert.That(Serialize(Root("<a x=\"1\" y=\"2\"/>"), parameters)).IsEqualTo("<a x=\"1\" y=\"2\"/>");
    }

    [Test]
    public async Task Xml_IndentAttributesAndLineEnding_UseTheLineEndingForTheBreaks(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("indent", Bool(true)),
            ("indent-attributes", Bool(true)),
            ("line-ending", Str("\\r\\n"))
        );

        await Assert
            .That(Serialize(Root("<a x=\"1\"><b/></a>"), parameters))
            .IsEqualTo("<a\r\n  x=\"1\">\r\n  <b/>\r\n</a>");
    }

    [Test]
    public async Task Xhtml_IndentAttributes_PutsEveryAttributeOnItsOwnLine(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xhtml")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert
            .That(Serialize(Root("<a x=\"1\" y=\"2\"><b z=\"3\"/></a>"), parameters))
            .IsEqualTo("<a\n  x=\"1\"\n  y=\"2\">\n  <b\n    z=\"3\"/>\n</a>");
    }

    [Test]
    public async Task Html_IndentAttributes_HasNoEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("html")), ("indent", Bool(true)), ("indent-attributes", Bool(true)));

        await Assert.That(Serialize(Root("<a x=\"1\" y=\"2\"/>"), parameters)).IsEqualTo("<a x=\"1\" y=\"2\"></a>");
    }

    [Test]
    public async Task BreakAttributes_ProcessingInstructionAndTrailingText_AreCopied(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = IndentationText.BreakAttributes("<?p <a x=\"1\">?>\n<b y=\"2\"/>\ntail", null);

        await Assert.That(result).IsEqualTo("<?p <a x=\"1\">?>\n<b\n  y=\"2\"/>\ntail");
    }

    [Test]
    public async Task BreakAttributes_UnterminatedConstructs_AreCopiedToTheEnd(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(IndentationText.BreakAttributes("<!-- <a x=\"1\">", null)).IsEqualTo("<!-- <a x=\"1\">");
        await Assert
            .That(IndentationText.BreakAttributes("<![CDATA[ <a x=\"1\">", null))
            .IsEqualTo("<![CDATA[ <a x=\"1\">");
        await Assert.That(IndentationText.BreakAttributes("<?p <a x=\"1\">", null)).IsEqualTo("<?p <a x=\"1\">");
    }

    [Test]
    public async Task BreakAttributes_UnterminatedTagAndLoneBracket_AreCopied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(IndentationText.BreakAttributes("<a x=\"1", null)).IsEqualTo("<a\n  x=\"1");
        await Assert.That(IndentationText.BreakAttributes("<", null)).IsEqualTo("<");
    }

    [Test]
    public async Task BreakAttributes_EndTagsAndSelfClosingSpace_AreNotBroken(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = IndentationText.BreakAttributes("<a >\n  <br />\n</a >", "\t");

        await Assert.That(result).IsEqualTo("<a >\n  <br />\n</a >");
    }

    [Test]
    public async Task BreakAttributes_TagAfterIndentation_UsesTheLineIndentation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = IndentationText.BreakAttributes("<a>\n\t<b x=\"1\"/>\n</a>", "\t");

        await Assert.That(result).IsEqualTo("<a>\n\t<b\n\t\tx=\"1\"/>\n</a>");
    }

    private static string Serialize(XdmSequence items, SerializationParameters parameters) =>
        SerializeFunction.SerializeItems(in items, parameters, XPathLimits.Default);

    private static SerializationParameters V40(params (string Key, XdmSequence Value)[] entries) =>
        SerializationParameters.Read(Map(entries), SerializationProfile.V40);

    private static XdmSequence Map(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return map.ToSequence();
    }

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Ints(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
