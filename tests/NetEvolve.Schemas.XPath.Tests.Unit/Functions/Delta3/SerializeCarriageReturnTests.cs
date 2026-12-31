namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The carriage return in the markup of the xml method (Serialization 4.0 draft, QT4 case <c>serialize-xml-165</c>): under
/// <see cref="SerializationProfile.V40"/> it is written as the reference <c>&amp;#xD;</c>, in text and in attribute values; under
/// <see cref="SerializationProfile.V31"/> and for the xhtml method it stays <c>&amp;#13;</c>.
/// </summary>
public class SerializeCarriageReturnTests
{
    [Test]
    public async Task V40_Xml_AtomicValue_WritesTheCarriageReturnAsAHexReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Str("a\tb\nc\rd"), Profile(SerializationProfile.V40))).IsEqualTo("a\tb\nc&#xD;d");
    }

    [Test]
    public async Task V40_Xml_ElementTextAndAttribute_WriteTheCarriageReturnAsAHexReference(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a b=\"x&#xD;y\">p&#xD;q</a>"), Profile(SerializationProfile.V40));

        await Assert.That(result).IsEqualTo("<a b=\"x&#xD;y\">p&#xD;q</a>");
    }

    [Test]
    public async Task V40_Xml_Version10_DoesNotRejectTheCarriageReturn(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Profile(
            SerializationProfile.V40,
            ("version", Str("1.0")),
            ("omit-xml-declaration", Bool(true))
        );

        await Assert.That(Serialize(Str("\r"), parameters)).IsEqualTo("&#xD;");
    }

    [Test]
    public async Task V31_Xml_KeepsTheDecimalReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a b=\"x&#xD;y\">p&#xD;q</a>"), Profile(SerializationProfile.V31));

        await Assert.That(result).IsEqualTo("<a b=\"x&#13;y\">p&#13;q</a>");
    }

    [Test]
    public async Task V40_Xhtml_KeepsTheDecimalReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Serialize(Root("<a>p&#xD;q</a>"), Profile(SerializationProfile.V40, ("method", Str("xhtml"))));

        await Assert.That(result).IsEqualTo("<a>p&#13;q</a>");
    }

    private static SerializationParameters Profile(
        SerializationProfile profile,
        params (string Key, XdmSequence Value)[] entries
    )
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return SerializationParameters.Read(map.ToSequence(), profile);
    }

    private static string Serialize(XdmSequence items, SerializationParameters parameters) =>
        SerializeFunction.SerializeItems(in items, parameters, XPathLimits.Default);

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
