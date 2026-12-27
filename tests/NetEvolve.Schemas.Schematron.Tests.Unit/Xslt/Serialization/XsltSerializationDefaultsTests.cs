namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Serialization;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The defaults of XSLT 4.0 for <c>indent</c> and <c>method</c> (XSLT 4.0, choosing a serialization method).</summary>
public class XsltSerializationDefaultsTests
{
    private static XdmMap Parameters(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), XdmSequence.Create(value));
        }

        return map;
    }

    private static XdmSequence MapResult() =>
        XdmSequence.Create(XdmItem.FromFunction(Parameters(("a", XdmItem.FromInteger(1)))));

    private static XdmSequence ArrayResult() =>
        XdmSequence.Create(XdmItem.FromFunction(XdmArray.Create([XdmSequence.Create(XdmItem.FromInteger(1))])));

    private static XdmSequence AtomicResult() => XdmSequence.Create(XdmItem.FromString("text"));

    private static string? Method(XdmMap map) => Text(map, "method");

    private static string? Text(XdmMap map, string key)
    {
        if (!map.TryGet(XdmItem.FromString(key), out var value) || value.Count != 1)
        {
            return null;
        }

        return value[0].TryGetString(out var text) ? text : null;
    }

    private static bool? Flag(XdmMap map, string key)
    {
        if (!map.TryGet(XdmItem.FromString(key), out var value) || value.Count != 1)
        {
            return null;
        }

        return value[0].TryGetBoolean(out var flag) ? flag : null;
    }

    [Test]
    [Arguments("html")]
    [Arguments("xhtml")]
    public async Task V40_HtmlFamilyWithoutIndent_IndentsByDefault(string method, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString(method))),
            AtomicResult(),
            SerializationProfile.V40
        );

        await Assert.That(Flag(result, "indent") is true).IsTrue();
        await Assert.That(Method(result)).IsEqualTo(method);
    }

    [Test]
    [Arguments("xml")]
    [Arguments("text")]
    [Arguments("json")]
    [Arguments("adaptive")]
    [Arguments("csv")]
    public async Task V40_OtherMethodsWithoutIndent_AddNoIndent(string method, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString(method))),
            AtomicResult(),
            SerializationProfile.V40
        );

        await Assert.That(Flag(result, "indent")).IsNull();
        await Assert.That(SerializationParameters.Read(result.ToSequence(), SerializationProfile.V40).Indent).IsFalse();
    }

    [Test]
    public async Task V40_ExplicitIndentNo_KeepsHtmlUnindented(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString("html")), ("indent", XdmItem.FromBoolean(false))),
            AtomicResult(),
            SerializationProfile.V40
        );

        await Assert.That(Flag(result, "indent") is false).IsTrue();
    }

    [Test]
    public async Task V40_ExplicitIndentYes_IsKept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString("xml")), ("indent", XdmItem.FromBoolean(true))),
            AtomicResult(),
            SerializationProfile.V40
        );

        await Assert.That(Flag(result, "indent") is true).IsTrue();
    }

    [Test]
    public async Task V40_IndentWithEmptySequence_CountsAsAbsent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromString("method"), XdmSequence.Create(XdmItem.FromString("html")))
            .Put(XdmItem.FromString("indent"), XdmSequence.Empty);

        var result = XsltSerializationDefaults.Apply(map, AtomicResult(), SerializationProfile.V40);

        await Assert.That(Flag(result, "indent") is true).IsTrue();
    }

    [Test]
    public async Task V40_MethodHtmlSetByALaterOverride_IndentsByDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The map is the merged one: the helper only sees the final method, wherever it came from.
        var declared = Parameters(("method", XdmItem.FromString("xml")));
        var merged = declared.Put(XdmItem.FromString("method"), XdmSequence.Create(XdmItem.FromString("html")));

        var result = XsltSerializationDefaults.Apply(merged, AtomicResult(), SerializationProfile.V40);

        await Assert.That(Flag(result, "indent") is true).IsTrue();
    }

    [Test]
    public async Task V40_NoMethodAndMapFirst_SelectsJson(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(XdmMap.Empty, MapResult(), SerializationProfile.V40);

        await Assert.That(Method(result)).IsEqualTo("json");
        await Assert.That(Flag(result, "indent")).IsNull();
    }

    [Test]
    public async Task V40_NoMethodAndArrayFirst_SelectsJson(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(XdmMap.Empty, ArrayResult(), SerializationProfile.V40);

        await Assert.That(Method(result)).IsEqualTo("json");
    }

    [Test]
    public async Task V40_NoMethodAndJNodeFirst_SelectsJson(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = XdmSequence.Create(XdmItem.FromInteger(1));
        var jnode = XPathJNode.Create(in value);

        var result = XsltSerializationDefaults.Apply(
            XdmMap.Empty,
            XdmSequence.Create(XdmItem.FromJNode(in jnode)),
            SerializationProfile.V40
        );

        await Assert.That(Method(result)).IsEqualTo("json");
    }

    [Test]
    public async Task V40_NoMethodAndMapAfterAnAtomicItem_KeepsTheDefaultMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var raw = XdmSequence.Create([XdmItem.FromString("first"), XdmItem.FromFunction(Parameters())]);

        var result = XsltSerializationDefaults.Apply(XdmMap.Empty, raw, SerializationProfile.V40);

        await Assert.That(Method(result)).IsNull();
    }

    [Test]
    public async Task V40_NoMethodAndAtomicOrEmptyResult_KeepsTheDefaultMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var atomic = XsltSerializationDefaults.Apply(XdmMap.Empty, AtomicResult(), SerializationProfile.V40);
        var empty = XsltSerializationDefaults.Apply(XdmMap.Empty, XdmSequence.Empty, SerializationProfile.V40);

        await Assert.That(Method(atomic)).IsNull();
        await Assert.That(Method(empty)).IsNull();
    }

    [Test]
    public async Task V40_ExplicitMethodWithMapFirst_IsKept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString("xml"))),
            MapResult(),
            SerializationProfile.V40
        );

        await Assert.That(Method(result)).IsEqualTo("xml");
    }

    [Test]
    public async Task V40_MapFirstAndEmptyMethodEntry_SelectsJson(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("method"), XdmSequence.Empty);

        var result = XsltSerializationDefaults.Apply(map, MapResult(), SerializationProfile.V40);

        await Assert.That(Method(result)).IsEqualTo("json");
    }

    [Test]
    public async Task V31_ChangesNothing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var html = Parameters(("method", XdmItem.FromString("html")));

        var indented = XsltSerializationDefaults.Apply(html, AtomicResult(), SerializationProfile.V31);
        var json = XsltSerializationDefaults.Apply(XdmMap.Empty, MapResult(), SerializationProfile.V31);

        await Assert.That(Flag(indented, "indent")).IsNull();
        await Assert.That(Method(json)).IsNull();
    }

    [Test]
    public async Task V40_Result_ReadsWithTheEffectiveDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var json = XsltSerializationDefaults.Apply(XdmMap.Empty, MapResult(), SerializationProfile.V40);
        var html = XsltSerializationDefaults.Apply(
            Parameters(("method", XdmItem.FromString("html"))),
            AtomicResult(),
            SerializationProfile.V40
        );

        await Assert
            .That(SerializationParameters.Read(json.ToSequence(), SerializationProfile.V40).Method)
            .IsEqualTo(SerializationMethod.Json);
        await Assert.That(SerializationParameters.Read(html.ToSequence(), SerializationProfile.V40).Indent).IsTrue();
    }
}
