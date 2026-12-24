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
/// The <c>line-ending</c> parameter (Serialization 4.0, draft), read under <see cref="SerializationProfile.V40"/>: every U+000A the
/// serializer writes is replaced, after character mapping and normalization, and the escapes <c>&amp;#xA;</c> and <c>&amp;#xD;</c> are not.
/// </summary>
public class SerializeLineEndingTests
{
    [Test]
    public async Task Xml_TextContent_ReplacesEveryLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("line-ending", Str("\\r\\n")));

        await Assert
            .That(Serialize(Root("<a>one\ntwo\nthree</a>"), parameters))
            .IsEqualTo("<a>one\r\ntwo\r\nthree</a>");
    }

    [Test]
    public async Task Xml_EscapesOfLineFeedAndCarriageReturn_AreNotReplaced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("line-ending", Str("\\r")));

        var result = Serialize(Root("<a b=\"x&#xA;y&#xD;z\">p&#xD;q\nr</a>"), parameters);

        await Assert.That(result).IsEqualTo("<a b=\"x&#10;y&#13;z\">p&#13;q\rr</a>");
    }

    [Test]
    public async Task Xml_Indent_UsesTheLineEndingForTheBreaks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xml")), ("indent", Bool(true)), ("line-ending", Str("\\r\\n")));

        var result = Serialize(Root("<a><b/><c/></a>"), parameters);

        await Assert.That(result).IsEqualTo("<a>\r\n  <b/>\r\n  <c/>\r\n</a>");
    }

    [Test]
    public async Task Xml_CdataSection_ReplacesTheLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("line-ending", Str("\\r")),
            (
                "cdata-section-elements",
                XdmSequence.Create(XdmItem.FromQName(new XdmQName(new XsdQName(string.Empty, "a"), null)))
            )
        );

        await Assert.That(Serialize(Root("<a>x\ny</a>"), parameters)).IsEqualTo("<a><![CDATA[x\ry]]></a>");
    }

    [Test]
    public async Task Xml_ItemSeparatorLineFeed_IsReplaced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("line-ending", Str("\\r")), ("item-separator", Str("\n")));
        var items = Many(XdmItem.FromString("a"), XdmItem.FromString("b"));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("a\rb");
    }

    [Test]
    public async Task Xml_DeclarationIsKept_AndLineFeedAfterIt_IsReplaced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xml")),
            ("omit-xml-declaration", Bool(false)),
            ("line-ending", Str("\\r\\n"))
        );

        await Assert
            .That(Serialize(Root("<a>1\n2</a>"), parameters))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a>1\r\n2</a>");
    }

    [Test]
    public async Task Html_TextAndAttributeValues_ReplaceTheLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("html")), ("line-ending", Str("\\r")));

        await Assert
            .That(Serialize(Root("<p title=\"a&#xA;b\">x\ny</p>"), parameters))
            .IsEqualTo("<p title=\"a\rb\">x\ry</p>");
    }

    [Test]
    public async Task Xhtml_TextContent_ReplacesTheLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xhtml")), ("line-ending", Str("\\r\\n")));

        await Assert
            .That(Serialize(Root("<p xmlns=\"http://www.w3.org/1999/xhtml\">x\ny</p>"), parameters))
            .IsEqualTo("<p xmlns=\"http://www.w3.org/1999/xhtml\">x\r\ny</p>");
    }

    [Test]
    public async Task Text_ReplacesEveryLineFeed_AndLeavesCarriageReturns(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("text")), ("line-ending", Str("\\r\\n")));
        var items = Single("a\nb\r\nc");

        await Assert.That(Serialize(items, parameters)).IsEqualTo("a\r\nb\r\r\nc");
    }

    [Test]
    public async Task Text_AfterTheCharacterMap_ReplacesTheLineFeedOfTheReplacement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var maps = XdmMap.Empty.Put(XdmItem.FromString("|"), Str("\n")).ToSequence();
        var parameters = V40(("method", Str("text")), ("line-ending", Str("\\r")), ("use-character-maps", maps));

        await Assert.That(Serialize(Single("a|b"), parameters)).IsEqualTo("a\rb");
    }

    [Test]
    public async Task Json_Indent_UsesTheLineEnding(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var array = XdmArray.Create(new[] { Ints(1), Ints(2) }).ToItem();
        var parameters = V40(("method", Str("json")), ("indent", Bool(true)), ("line-ending", Str("\\r\\n")));

        await Assert.That(Serialize(XdmSequence.Create(array), parameters)).IsEqualTo("[\r\n  1,\r\n  2\r\n]");
    }

    [Test]
    public async Task Json_Lines_UsesTheLineEndingBetweenTheItems(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)), ("line-ending", Str("\\r")));

        await Assert
            .That(Serialize(Many(XdmItem.FromInteger(1), XdmItem.FromInteger(2)), parameters))
            .IsEqualTo("1\r2");
    }

    [Test]
    public async Task Json_EscapedLineFeedInAString_IsNotReplaced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("line-ending", Str("\\r\\n")));

        await Assert.That(Serialize(Single("a\nb"), parameters)).IsEqualTo("\"a\\nb\"");
    }

    [Test]
    public async Task LineEnding_UnderV31_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("method", Str("text")), ("line-ending", Str("\r\n"))));

        await Assert.That(Serialize(Single("a\nb"), parameters)).IsEqualTo("a\nb");
    }

    [Test]
    public async Task LineEnding_Absent_LeavesTheLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("text")));

        await Assert.That(Serialize(Single("a\nb"), parameters)).IsEqualTo("a\nb");
    }

    [Test]
    public async Task LineEnding_LineFeed_KeepsTheOutput(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("text")), ("line-ending", Str("\\n")));

        await Assert.That(Serialize(Single("a\nb"), parameters)).IsEqualTo("a\nb");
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

    private static XdmSequence Many(params XdmItem[] items) =>
        XdmSequence.Create(new System.ReadOnlySpan<XdmItem>(items));

    private static XdmSequence Single(string value) => Str(value);

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Ints(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
