namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>escape-solidus</c> and <c>json-lines</c> parameters of the json output method (Serialization 4.0, draft), read under
/// <see cref="SerializationProfile.V40"/>.
/// </summary>
public class SerializeJsonSolidusAndLinesTests
{
    [Test]
    public async Task EscapeSolidus_Default_EscapesTheSolidus(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create(XdmItem.FromString("a/b"));

        await Assert.That(Serialize(items, V40(("method", Str("json"))))).IsEqualTo("\"a\\/b\"");
    }

    [Test]
    public async Task EscapeSolidus_No_LeavesTheSolidusInStringsAndKeys(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("k/1"), XdmSequence.Create(XdmItem.FromString("a/b")));
        var parameters = V40(("method", Str("json")), ("escape-solidus", Bool(false)));

        await Assert.That(Serialize(map.ToSequence(), parameters)).IsEqualTo("{\"k/1\":\"a/b\"}");
    }

    [Test]
    public async Task EscapeSolidus_No_KeepsTheOtherEscapes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create(XdmItem.FromString("\"/\\\n"));
        var parameters = V40(("method", Str("json")), ("escape-solidus", Bool(false)));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("\"\\\"/\\\\\\n\"");
    }

    [Test]
    public async Task EscapeSolidus_UnderV31_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create(XdmItem.FromString("a/b"));
        var parameters = SerializationParameters.Read(Map(("method", Str("json")), ("escape-solidus", Bool(false))));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("\"a\\/b\"");
    }

    [Test]
    public async Task JsonLines_JoinsTheItemsWithOneLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(
            XdmItem.FromInteger(1),
            XdmItem.FromString("two"),
            XdmArray.Create(new[] { Ints(3), Ints(4) }).ToItem(),
            XdmItem.FromBoolean(true)
        );
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("1\n\"two\"\n[3,4]\ntrue");
    }

    [Test]
    public async Task JsonLines_EmptyInput_IsTheEmptyString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)));

        await Assert.That(Serialize(XdmSequence.Empty, parameters)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task JsonLines_OneItem_HasNoTrailingLineFeed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)));

        await Assert.That(Serialize(XdmSequence.Create(XdmItem.FromInteger(7)), parameters)).IsEqualTo("7");
    }

    [Test]
    public async Task JsonLines_IgnoresTheItemSeparator(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromInteger(1), XdmItem.FromInteger(2));
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)), ("item-separator", Str("|")));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("1\n2");
    }

    [Test]
    public async Task JsonLines_WithIndent_HasNoLineBreakInsideAnItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var first = XdmItem.FromFunction(XdmMap.Empty.Put(XdmItem.FromString("a"), Ints(1)));
        var second = XdmArray.Create(new[] { Ints(1), Ints(2) }).ToItem();
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)), ("indent", Bool(true)));

        var text = Serialize(Many(first, second), parameters);

        await Assert.That(text.Split('\n').Length).IsEqualTo(2);
        await Assert.That(text.Contains('\r', System.StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task JsonLines_EscapesLineBreaksInStrings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromString("a\r\nb"), XdmItem.FromString("c"));
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("\"a\\r\\nb\"\n\"c\"");
    }

    [Test]
    public async Task JsonLines_WithEscapeSolidusNo_AppliesToEveryLine(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromString("a/b"), XdmItem.FromString("c/d"));
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)), ("escape-solidus", Bool(false)));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("\"a/b\"\n\"c/d\"");
    }

    [Test]
    public async Task JsonLines_RejectsAnItemThatIsNotSerializable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromDouble(double.NaN));
        var parameters = V40(("method", Str("json")), ("json-lines", Bool(true)), ("canonical", Bool(true)));

        var exception = Assert.Throws<XPathException>(() => _ = Serialize(items, parameters));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo("SERE0020");
    }

    [Test]
    public async Task WithoutJsonLines_SeveralItems_StillFail(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromInteger(1), XdmItem.FromInteger(2));
        var exception = Assert.Throws<XPathException>(() =>
            _ = Serialize(items, V40(("method", Str("json")), ("json-lines", Bool(false))))
        );

        await Assert.That(exception.Diagnostic.Code).IsEqualTo("SERE0023");
    }

    [Test]
    public async Task JsonLines_UnderV31_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(XdmItem.FromInteger(1), XdmItem.FromInteger(2));
        var parameters = SerializationParameters.Read(Map(("method", Str("json")), ("json-lines", Bool(true))));

        var exception = Assert.Throws<XPathException>(() => _ = Serialize(items, parameters));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo("SERE0023");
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

    private static XdmSequence Many(params XdmItem[] items) =>
        XdmSequence.Create(new System.ReadOnlySpan<XdmItem>(items));

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Ints(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
