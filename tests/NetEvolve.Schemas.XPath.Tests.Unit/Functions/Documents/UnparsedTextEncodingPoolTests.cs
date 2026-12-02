namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One absolute URI is one resolver request, whatever the spelling of the encoding argument: the text functions are stable (Functions and
/// Operators 3.1, 14.8.5), and every request counts against the limit of external resources.
/// </summary>
public class UnparsedTextEncodingPoolTests
{
    private const string T = "http://example.com/dir/t.txt";

    private static string RunIn(string local, XPathEvaluationContext context, params string[] arguments) =>
        DocumentsHarness.RunFunction(local, XPathVersion.V30, XPathHostRequirements.None, context, arguments);

    [Test]
    public async Task UnparsedText_EverySpellingOfTheEncoding_AsksTheResolverOnce(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(T, "café");
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(RunIn("unparsed-text", context, T)).IsEqualTo("café");
        await Assert.That(RunIn("unparsed-text", context, T, "utf-8")).IsEqualTo("café");
        await Assert.That(RunIn("unparsed-text", context, T, "UTF-8")).IsEqualTo("café");
        await Assert.That(RunIn("unparsed-text-available", context, T, "Utf-8")).IsEqualTo("true");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task UnparsedText_TheSameBytesDecodedPerEncoding_GiveEachItsOwnText(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(T, "café");
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(RunIn("unparsed-text", context, T, "UTF-8")).IsEqualTo("café");
        await Assert.That(RunIn("unparsed-text", context, T, "iso-8859-1")).IsEqualTo("cafÃ©");
        await Assert.That(RunIn("unparsed-text-available", context, T, "ISO-8859-1")).IsEqualTo("true");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task UnparsedText_AFailedRequest_IsRememberedForEverySpellingOfTheEncoding(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(RunIn("unparsed-text-available", context, T, "utf-8")).IsEqualTo("false");
        await Assert.That(RunIn("unparsed-text-available", context, T, "UTF-8")).IsEqualTo("false");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }
}
