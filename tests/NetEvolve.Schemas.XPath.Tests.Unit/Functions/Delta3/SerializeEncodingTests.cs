namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The serialization parameters <c>encoding</c>, <c>normalization-form</c>, and <c>byte-order-mark</c> (XSLT and XQuery
/// Serialization 3.1, section 3) as <c>fn:serialize</c> reads them. The result is a string, so <c>byte-order-mark</c> has no
/// observable effect.
/// </summary>
public class SerializeEncodingTests
{
    [Test]
    public async Task Encoding_IsWrittenInTheDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("encoding", XdmItem.FromString("ISO-8859-1"))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><a/>");
    }

    [Test]
    public async Task Encoding_UnrepresentableCharacterInText_IsAReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("US-ASCII")));

        await Assert
            .That(Serialize(Root("<a>caf\u00e9 \u20ac</a>"), parameters))
            .IsEqualTo("<a>caf&#xE9; &#x20AC;</a>");
    }

    [Test]
    public async Task Encoding_UnrepresentableCharacterInAttribute_IsAReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("ISO-8859-1")));

        await Assert
            .That(Serialize(Root("<a b=\"\u20ac \u00e9\"/>"), parameters))
            .IsEqualTo("<a b=\"&#x20AC; \u00e9\"/>");
    }

    [Test]
    public async Task Encoding_SurrogatePair_IsOneReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("US-ASCII")));

        await Assert.That(Serialize(Root("<a>\U0001F600</a>"), parameters)).IsEqualTo("<a>&#x1F600;</a>");
    }

    [Test]
    public async Task Encoding_Utf8_KeepsEveryCharacter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("utf-8")));

        await Assert.That(Serialize(Root("<a>\u20ac</a>"), parameters)).IsEqualTo("<a>\u20ac</a>");
    }

    [Test]
    public async Task Encoding_UnrepresentableCharacterInComment_IsAnError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("US-ASCII")));

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Root("<a><!--\u20ac--></a>"), parameters))
            .IsEqualTo("SERE0008");
    }

    [Test]
    public async Task Encoding_UnrepresentableCharacterInText_OfTheTextMethod_IsAnError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", XdmItem.FromString("text")), ("encoding", XdmItem.FromString("US-ASCII")));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a>\u20ac</a>"), parameters)).IsEqualTo("SERE0008");
    }

    [Test]
    public async Task Encoding_Unknown_IsAnError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("encoding", XdmItem.FromString("no-such-encoding")));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SESU0007");
    }

    [Test]
    public async Task Encoding_FromAnElement_IsApplied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">"
                + "<output:encoding value=\"US-ASCII\"/></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Root("<a>\u00e9</a>"), parameters)).IsEqualTo("<a>&#xE9;</a>");
    }

    [Test]
    public async Task Encoding_CharacterMapReplacement_IsNotEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var characters = XdmMap.Empty.Put(XdmItem.FromString("x"), XdmSequence.Create(XdmItem.FromString("\u00e9")));
        var parameters = Map(
            ("encoding", XdmItem.FromString("US-ASCII")),
            ("use-character-maps", XdmItem.FromFunction(characters))
        );

        await Assert.That(Serialize(Root("<a>x\u00fc</a>"), parameters)).IsEqualTo("<a>\u00e9&#xFC;</a>");
    }

    [Test]
    [Arguments("NFC", "\u00e9")]
    [Arguments("NFD", "e\u0301")]
    [Arguments("NFKC", "\u00e9")]
    [Arguments("NFKD", "e\u0301")]
    [Arguments("none", "e\u0301")]
    public async Task NormalizationForm_NormalizesTheResult(
        string form,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("normalization-form", XdmItem.FromString(form)));

        await Assert.That(Serialize(Root("<a>e\u0301</a>"), parameters)).IsEqualTo("<a>" + expected + "</a>");
    }

    [Test]
    public async Task NormalizationForm_Compatibility_FoldsLigatures(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("normalization-form", XdmItem.FromString("NFKC")));

        await Assert.That(Serialize(Root("<a>\uFB01</a>"), parameters)).IsEqualTo("<a>fi</a>");
    }

    [Test]
    public async Task NormalizationForm_AppliesToTheTextMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", XdmItem.FromString("text")), ("normalization-form", XdmItem.FromString("NFC")));

        await Assert.That(Serialize(Root("<a>e\u0301</a>"), parameters)).IsEqualTo("\u00e9");
    }

    [Test]
    public async Task NormalizationForm_Default_LeavesTheResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Root("<a>e\u0301</a>"), XdmSequence.Empty)).IsEqualTo("<a>e\u0301</a>");
    }

    [Test]
    [Arguments("NFC-ish")]
    [Arguments("fully-normalized")]
    public async Task NormalizationForm_Unsupported_IsAnError(string form, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("normalization-form", XdmItem.FromString(form)));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SESU0011");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ByteOrderMark_HasNoEffectOnTheString(bool value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("byte-order-mark", XdmItem.FromBoolean(value)));

        await Assert.That(Serialize(Root("<a>t</a>"), parameters)).IsEqualTo("<a>t</a>");
    }

    [Test]
    public async Task ByteOrderMark_NotABoolean_IsAnError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("byte-order-mark", XdmItem.FromString("maybe")));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsNotEqualTo(string.Empty);
    }

    [Test]
    public async Task ByteOrderMark_FromAnElement_HasNoEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\">"
                + "<output:byte-order-mark value=\"yes\"/></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<a/>");
    }

    private static string Serialize(XdmSequence items, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", items, parameters)[0].TryGetString(out var text);
        return text!;
    }

    private static XdmSequence Map(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), XdmSequence.Create(value));
        }

        return map.ToSequence();
    }

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }
}
