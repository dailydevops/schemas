namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The json method of <c>fn:serialize</c> writes a character that the encoding cannot represent as an escape sequence.</summary>
public class SerializeJsonEncodingTests
{
    [Test]
    [Arguments("ISO-8859-1", "\U0001D11E", "\"\\uD834\\uDD1E\"")]
    [Arguments("ISO-8859-1", "\u20AC", "\"\\u20AC\"")]
    [Arguments("ISO-8859-1", "\u00E9", "\"\u00E9\"")]
    [Arguments("US-ASCII", "a\u00E9b", "\"a\\u00E9b\"")]
    [Arguments("UTF-8", "\U0001D11E", "\"\U0001D11E\"")]
    [Arguments("UTF-16", "\U0001D11E\u20AC", "\"\U0001D11E\u20AC\"")]
    public async Task Json_Character_IsEscapedOnlyWhenTheEncodingCannotHoldIt(
        string encoding,
        string value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(("method", "json"), ("encoding", encoding));

        await Assert.That(Serialize(Delta3Harness.Str(value), parameters)).IsEqualTo(expected);
    }

    [Test]
    public async Task Json_ObjectKey_IsEscapedLikeAString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = XdmMap.Empty.Put(XdmItem.FromString("k\u20AC"), Delta3Harness.Str("v\U0001D11E")).ToSequence();

        await Assert
            .That(Serialize(value, Options(("method", "json"), ("encoding", "ISO-8859-1"))))
            .IsEqualTo("{\"k\\u20AC\":\"v\\uD834\\uDD1E\"}");
    }

    private static XdmSequence Options(params (string Key, string Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), Delta3Harness.Str(value));
        }

        return map.ToSequence();
    }

    private static string Serialize(XdmSequence value, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", value, parameters)[0].TryGetString(out var text);
        return text!;
    }
}
