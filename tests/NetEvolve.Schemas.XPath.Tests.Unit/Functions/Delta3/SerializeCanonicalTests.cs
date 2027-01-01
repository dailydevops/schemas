namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>canonical</c> parameter (Serialization 4.0, draft, qtspecs f0c99407), read under <see cref="SerializationProfile.V40"/>: Canonical XML 1.1
/// with comments for the xml and xhtml methods, RFC 8785 for the json method, and <c>SERE0024</c> when canonicalization fails.
/// </summary>
public class SerializeCanonicalTests
{
    private const string Xhtml = "http://www.w3.org/1999/xhtml";

    [Test]
    public async Task Xml_AttributesAndEmptyElements_AreCanonical(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Document("<a  b='1'   a=\"2\"><c/></a>"), V40(("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("<a a=\"2\" b=\"1\"><c></c></a>");
    }

    [Test]
    public async Task Xml_NamespaceDeclarationsPrecedeTheSortedAttributes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(
            Document("<a xmlns:z=\"urn:z\" xmlns:b=\"urn:b\" z:x=\"1\" b:y=\"2\" q=\"3\"/>"),
            V40(("canonical", Bool(true)))
        );

        await Assert.That(result).IsEqualTo("<a xmlns:b=\"urn:b\" xmlns:z=\"urn:z\" q=\"3\" b:y=\"2\" z:x=\"1\"></a>");
    }

    [Test]
    public async Task Xml_CommentsAndInstructionsOutsideTheRoot_AreSeparatedByLineFeeds(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Document("<!--one--><?target data?><a/><!--two-->"), V40(("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("<!--one-->\n<?target data?>\n<a></a>\n<!--two-->");
    }

    [Test]
    public async Task Xml_Comment_InsideTheRoot_IsKept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a><!-- c --><b/></a>"), V40(("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("<a><!-- c --><b></b></a>");
    }

    [Test]
    public async Task Xml_TextAndAttributeValues_AreEscapedTheCanonicalWay(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(
            Root("<a b=\"&quot;&#9;&#10;&#13;&amp;&lt;>\">&amp;&lt;&gt;&#13;\"</a>"),
            V40(("canonical", Bool(true)))
        );

        await Assert.That(result).IsEqualTo("<a b=\"&quot;&#x9;&#xA;&#xD;&amp;&lt;>\">&amp;&lt;&gt;&#xD;\"</a>");
    }

    [Test]
    public async Task Xml_CdataSection_IsWrittenAsText(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a><![CDATA[x<y]]></a>"), V40(("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("<a>x&lt;y</a>");
    }

    [Test]
    public async Task Xml_OtherParameters_AreIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("canonical", Bool(true)),
            ("indent", Bool(true)),
            ("omit-xml-declaration", Bool(false)),
            ("version", Str("1.1")),
            ("standalone", Bool(true)),
            ("doctype-system", Str("a.dtd")),
            ("line-ending", Str("\\r\\n")),
            ("indent-unit", Str("\\t")),
            ("indent-attributes", Bool(true)),
            ("item-separator", Str("#")),
            ("encoding", Str("US-ASCII")),
            (
                "cdata-section-elements",
                XdmSequence.Create(XdmItem.FromQName(new XdmQName(new XsdQName(string.Empty, "a"), null)))
            )
        );

        var result = Serialize(Root("<a x=\"1\">p\nq<b/>é</a>"), parameters);

        await Assert.That(result).IsEqualTo("<a x=\"1\">p\nq<b></b>é</a>");
    }

    [Test]
    public async Task Xml_NormalizationForm_IsApplied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(
            Root("<a>e\u0301</a>"),
            V40(("canonical", Bool(true)), ("normalization-form", Str("NFC")))
        );

        await Assert.That(result).IsEqualTo("<a>\u00e9</a>");
    }

    [Test]
    public async Task Xml_NoCanonical_StillWritesTheRegularForm(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a b=\"1\"><c/></a>"), V40(("canonical", Bool(false))));

        await Assert.That(result).IsEqualTo("<a b=\"1\"><c/></a>");
    }

    [Test]
    public async Task Xhtml_WritesTheCanonicalFormAndIgnoresTheDoctypeAndIndent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xhtml")),
            ("canonical", Bool(true)),
            ("indent", Bool(true)),
            ("doctype-system", Str("a.dtd"))
        );

        var result = Serialize(Root($"<html xmlns=\"{Xhtml}\"><br/><p>x</p></html>"), parameters);

        await Assert.That(result).IsEqualTo($"<html xmlns=\"{Xhtml}\"><br></br><p>x</p></html>");
    }

    [Test]
    public async Task Xhtml_IncludeContentType_StillAddsTheMetaElement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("xhtml")), ("canonical", Bool(true)), ("encoding", Str("ISO-8859-1")));

        var result = Serialize(Root($"<html xmlns=\"{Xhtml}\"><head><title>t</title></head></html>"), parameters);

        await Assert
            .That(result)
            .IsEqualTo($"<html xmlns=\"{Xhtml}\"><head><meta charset=\"UTF-8\"></meta><title>t</title></head></html>");
    }

    [Test]
    public async Task Xhtml_IncludeContentTypeNo_AddsNoMetaElement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xhtml")),
            ("canonical", Bool(true)),
            ("include-content-type", Bool(false))
        );

        var result = Serialize(Root($"<html xmlns=\"{Xhtml}\"><head><title>t</title></head></html>"), parameters);

        await Assert.That(result).IsEqualTo($"<html xmlns=\"{Xhtml}\"><head><title>t</title></head></html>");
    }

    [Test]
    public async Task Xhtml_EscapeUriAttributes_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("xhtml")),
            ("canonical", Bool(true)),
            ("include-content-type", Bool(false))
        );

        var result = Serialize(Root($"<a xmlns=\"{Xhtml}\" href=\"x\u00e9\"/>"), parameters);

        await Assert.That(result).IsEqualTo($"<a xmlns=\"{Xhtml}\" href=\"x\u00e9\"></a>");
    }

    [Test]
    public async Task Xml_AnElementAmongSeveralItems_IsSERE0024(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(Root("<a/>")[0], Root("<b/>")[0]);

        await Assert.That(ErrorOf(items, V40(("canonical", Bool(true))))).IsEqualTo("SERE0024");
    }

    [Test]
    public async Task Xml_TextOutsideTheRoot_IsSERE0024(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("canonical", Bool(true)));

        await Assert.That(ErrorOf(Many(XdmItem.FromString("a")), parameters)).IsEqualTo("SERE0024");
        await Assert.That(ErrorOf(Many(Root("<a/>")[0], XdmItem.FromString("x")), parameters)).IsEqualTo("SERE0024");
    }

    [Test]
    public async Task Xml_EmptySequence_IsSERE0024(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ErrorOf(XdmSequence.Empty, V40(("canonical", Bool(true))))).IsEqualTo("SERE0024");
    }

    [Test]
    public async Task Xml_RelativeNamespaceUri_IsSERE0024(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(ErrorOf(Root("<a xmlns=\"relative/uri\"/>"), V40(("canonical", Bool(true)))))
            .IsEqualTo("SERE0024");
    }

    [Test]
    [Arguments("text")]
    [Arguments("html")]
    [Arguments("adaptive")]
    [Arguments("csv")]
    public async Task OtherMethods_CannotBeCanonical_AreSERE0024(string method, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(ErrorOf(Root("<a/>"), V40(("method", Str(method)), ("canonical", Bool(true)))))
            .IsEqualTo("SERE0024");
    }

    [Test]
    [Arguments("true", true)]
    [Arguments(" 1 ", true)]
    [Arguments("false", false)]
    [Arguments("0", false)]
    public async Task Canonical_UntypedAtomicValue_IsCastToBoolean(
        string lexical,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("canonical", XdmSequence.Create(XdmItem.FromUntypedAtomic(lexical))));

        await Assert.That(parameters.Canonical).IsEqualTo(expected);
    }

    [Test]
    public async Task Canonical_UntypedAtomicValueThatIsNoBoolean_IsFORG0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failure = Assert.Throws<XPathException>(() =>
            V40(("canonical", XdmSequence.Create(XdmItem.FromUntypedAtomic("yes"))))
        );

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task V31_Canonical_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("canonical", Bool(true))), SerializationProfile.V31);

        await Assert.That(Serialize(Root("<a><c/></a>"), parameters)).IsEqualTo("<a><c/></a>");
    }

    [Test]
    public async Task Json_MapKeys_AreSortedByUtf16CodeUnits(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromString("\uFF5E"), Str("c"))
            .Put(XdmItem.FromString("\U0001F600"), Str("b"))
            .Put(XdmItem.FromString("a"), Str("a"))
            .Put(XdmItem.FromString("B"), Str("z"));

        var result = Serialize(map.ToSequence(), V40(("method", Str("json")), ("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("{\"B\":\"z\",\"a\":\"a\",\"\U0001F600\":\"b\",\"\uFF5E\":\"c\"}");
    }

    [Test]
    public async Task Json_NestedMapsAndArrays_AreCanonicalToo(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var inner = XdmMap.Empty.Put(XdmItem.FromString("y"), Ints(1)).Put(XdmItem.FromString("x"), Ints(2));
        var array = XdmArray.Empty.Append(inner.ToSequence()).Append(Bool(true));
        var map = XdmMap.Empty.Put(XdmItem.FromString("k"), XdmSequence.Create(array.ToItem()));

        var result = Serialize(map.ToSequence(), V40(("method", Str("json")), ("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("{\"k\":[{\"x\":2,\"y\":1},true]}");
    }

    [Test]
    [Arguments(100.0, "100")]
    [Arguments(1e21, "1e+21")]
    [Arguments(1e-7, "1e-7")]
    [Arguments(0.000001, "0.000001")]
    [Arguments(-0.0, "0")]
    [Arguments(1.5, "1.5")]
    [Arguments(-2.5e-10, "-2.5e-10")]
    [Arguments(1e6, "1000000")]
    [Arguments(333333333.33333329, "333333333.3333333")]
    [Arguments(9007199254740992.0, "9007199254740992")]
    [Arguments(1.7976931348623157e308, "1.7976931348623157e+308")]
    public async Task Json_Double_IsWrittenLikeEcmaScript(
        double value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(
            XdmSequence.Create(XdmItem.FromDouble(value)),
            V40(("method", Str("json")), ("canonical", Bool(true)))
        );

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task Json_IntegerAndDecimal_AreWrittenAsDouble(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)));
        var big = XdmSequence.Create(
            XdmItem.FromDecimal(
                new XsdDecimal(
                    System.Numerics.BigInteger.Parse(
                        "12345678901234567890",
                        System.Globalization.CultureInfo.InvariantCulture
                    ),
                    0
                )
            )
        );

        await Assert.That(Serialize(Ints(42), parameters)).IsEqualTo("42");
        await Assert.That(Serialize(Ints(long.MaxValue), parameters)).IsEqualTo("9223372036854776000");
        await Assert.That(Serialize(big, parameters)).IsEqualTo("12345678901234567000");
        await Assert
            .That(Serialize(XdmSequence.Create(XdmItem.FromDecimal(new XsdDecimal(110, 2))), parameters))
            .IsEqualTo("1.1");
    }

    [Test]
    [Arguments(double.NaN)]
    [Arguments(double.PositiveInfinity)]
    [Arguments(double.NegativeInfinity)]
    public async Task Json_NotFiniteNumber_IsSERE0020(double value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create(XdmItem.FromDouble(value));

        await Assert
            .That(ErrorOf(items, V40(("method", Str("json")), ("canonical", Bool(true)))))
            .IsEqualTo("SERE0020");
    }

    [Test]
    public async Task Json_Strings_UseTheMinimalEscapes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(
            ("method", Str("json")),
            ("canonical", Bool(true)),
            ("escape-solidus", Bool(true)),
            ("encoding", Str("US-ASCII"))
        );

        var result = Serialize(Str("a/b\"\\\b\f\n\r\t\u0001\u001f\u007f\u0085é"), parameters);

        await Assert.That(result).IsEqualTo("\"a/b\\\"\\\\\\b\\f\\n\\r\\t\\u0001\\u001f\u007f\u0085é\"");
    }

    [Test]
    public async Task Json_KeysAndStrings_AreNormalized(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("e\u0301"), Str("e\u0301"));
        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)), ("normalization-form", Str("NFC")));

        await Assert.That(Serialize(map.ToSequence(), parameters)).IsEqualTo("{\"\u00e9\":\"\u00e9\"}");
    }

    [Test]
    public async Task Json_IndentAndCharacterMaps_AreIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("b"), Str("x")).Put(XdmItem.FromString("a"), Ints(1));
        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)), ("indent", Bool(true)));

        await Assert.That(Serialize(map.ToSequence(), parameters)).IsEqualTo("{\"a\":1,\"b\":\"x\"}");
    }

    [Test]
    public async Task Json_EmptySequence_IsNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(XdmSequence.Empty, V40(("method", Str("json")), ("canonical", Bool(true))));

        await Assert.That(result).IsEqualTo("null");
    }

    [Test]
    public async Task Json_Lines_StaysInEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)), ("json-lines", Bool(true)));

        await Assert
            .That(Serialize(Many(XdmItem.FromDouble(1e21), XdmItem.FromString("/")), parameters))
            .IsEqualTo("1e+21\n\"/\"");
    }

    [Test]
    public async Task Json_DuplicateNames_AreAlwaysAnError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("1"), Ints(1)).Put(XdmItem.FromInteger(1), Ints(2));
        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)), ("allow-duplicate-names", Bool(true)));

        await Assert.That(ErrorOf(map.ToSequence(), parameters)).IsEqualTo("SERE0022");
    }

    [Test]
    public async Task Json_Node_IsSerializedCanonicallyAsAString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("canonical", Bool(true)));

        await Assert
            .That(Serialize(Root("<a b=\"1\"><c/></a>"), parameters))
            .IsEqualTo("\"<a b=\\\"1\\\"><c></c></a>\"");
    }

    private static string Serialize(XdmSequence items, SerializationParameters parameters) =>
        SerializeFunction.SerializeItems(in items, parameters, XPathLimits.Default);

    private static string ErrorOf(XdmSequence items, SerializationParameters parameters)
    {
        try
        {
            _ = Serialize(items, parameters);
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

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

    private static XdmSequence Document(string xml) => Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml));

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }

    private static XdmSequence Many(params XdmItem[] items) => XdmSequence.Create(new ReadOnlySpan<XdmItem>(items));

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Ints(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
