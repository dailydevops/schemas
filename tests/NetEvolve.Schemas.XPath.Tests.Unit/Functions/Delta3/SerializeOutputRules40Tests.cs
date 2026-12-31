namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The output rules of <c>fn:serialize</c> that Serialization 4.0 changes: the json method writes NaN and the infinities, the canonical
/// json form rejects them with SERE0020, and the adaptive method writes a map without the keyword <c>map</c>. XPath 3.1 keeps its output.
/// </summary>
public class SerializeOutputRules40Tests
{
    [Test]
    [Arguments(double.NaN, "null")]
    [Arguments(double.PositiveInfinity, "1e9999")]
    [Arguments(double.NegativeInfinity, "-1e9999")]
    public async Task Json_NotFiniteDouble_IsWrittenUnderV40(
        double value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var item = XdmItem.FromDouble(value);

        await Assert.That(Serialize(XPathVersion.V40, One(item), Json)).IsEqualTo(expected);
        await Assert.That(Serialize(XPathVersion.V40, Array(One(item)), Json)).IsEqualTo($"[{expected}]");
        await Assert
            .That(Serialize(XPathVersion.V40, XdmMap.Empty.Put(XdmItem.FromString("k"), One(item)).ToSequence(), Json))
            .IsEqualTo($"{{\"k\":{expected}}}");
    }

    [Test]
    [Arguments(float.NaN, "null")]
    [Arguments(float.PositiveInfinity, "1e9999")]
    [Arguments(float.NegativeInfinity, "-1e9999")]
    public async Task Json_NotFiniteFloat_IsWrittenUnderV40(
        float value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(XPathVersion.V40, One(XdmItem.FromFloat(value)), Json)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(double.NaN)]
    [Arguments(double.PositiveInfinity)]
    [Arguments(double.NegativeInfinity)]
    public async Task Json_NotFiniteDouble_StaysSere0020UnderV31(double value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", XPathVersion.V31, One(XdmItem.FromDouble(value)), Json))
            .IsEqualTo("SERE0020");
    }

    [Test]
    [Arguments(double.NaN)]
    [Arguments(double.PositiveInfinity)]
    [Arguments(double.NegativeInfinity)]
    public async Task CanonicalJson_NotFiniteDouble_IsSere0020(double value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(("method", Delta3Harness.Str("json")), ("canonical", Bool(true)));

        await Assert
            .That(
                Delta3Harness.ErrorOf("serialize", XPathVersion.V40, Array(One(XdmItem.FromDouble(value))), parameters)
            )
            .IsEqualTo("SERE0020");
    }

    [Test]
    public async Task Adaptive_Map_IsWrittenWithoutTheKeywordUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromInteger(1), One(XdmItem.FromBoolean(true)))
            .Put(XdmItem.FromInteger(2), One(XdmItem.FromBoolean(false)))
            .ToSequence();

        await Assert.That(Serialize(XPathVersion.V40, map, Adaptive)).IsEqualTo("{1:true(),2:false()}");
        await Assert.That(Serialize(XPathVersion.V31, map, Adaptive)).IsEqualTo("map{1:true(),2:false()}");
        await Assert.That(Serialize(XPathVersion.V40, XdmMap.Empty.ToSequence(), Adaptive)).IsEqualTo("{}");
        await Assert.That(Serialize(XPathVersion.V31, XdmMap.Empty.ToSequence(), Adaptive)).IsEqualTo("map{}");
    }

    [Test]
    public async Task Adaptive_NestedMaps_AreWrittenWithoutTheKeywordUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var inner = XdmMap.Empty.Put(XdmItem.FromString("b"), Delta3Harness.Ints(1, 2));
        var outer = XdmMap.Empty.Put(XdmItem.FromString("a"), inner.ToSequence());
        var array = Array(outer.ToSequence());

        await Assert.That(Serialize(XPathVersion.V40, outer.ToSequence(), Adaptive)).IsEqualTo("{\"a\":{\"b\":(1,2)}}");
        await Assert.That(Serialize(XPathVersion.V40, array, Adaptive)).IsEqualTo("[{\"a\":{\"b\":(1,2)}}]");
        await Assert
            .That(Serialize(XPathVersion.V31, outer.ToSequence(), Adaptive))
            .IsEqualTo("map{\"a\":map{\"b\":(1,2)}}");
    }

    [Test]
    public async Task Adaptive_Map_KeepsTheOrderOfItsEntriesUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromString("a"), Delta3Harness.Ints(1))
            .Put(XdmItem.FromString("v"), Delta3Harness.Ints(2))
            .Put(XdmItem.FromString("r"), Delta3Harness.Ints(5))
            .Put(XdmItem.FromString("h"), Delta3Harness.Ints(7))
            .ToSequence();

        await Assert.That(Serialize(XPathVersion.V40, map, Adaptive)).IsEqualTo("{\"a\":1,\"v\":2,\"r\":5,\"h\":7}");
    }

    private static XdmSequence Json => Options(("method", Delta3Harness.Str("json")));

    private static XdmSequence Adaptive => Options(("method", Delta3Harness.Str("adaptive")));

    private static XdmSequence One(XdmItem item) => XdmSequence.Create(item);

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));

    private static XdmSequence Array(params XdmSequence[] members) =>
        XdmSequence.Create(XdmArray.Create(members).ToItem());

    private static XdmSequence Options(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return map.ToSequence();
    }

    private static string Serialize(XPathVersion version, XdmSequence value, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", version, value, parameters)[0].TryGetString(out var text);
        return text!;
    }
}
