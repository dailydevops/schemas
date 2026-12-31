namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.QNames;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The XPath 4.0 rules of <c>fn:resolve-uri</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49).</summary>
public class ResolveUri40Tests
{
    private static string Show(string expression, XPathVersion version = XPathVersion.V40)
    {
        var compiled = ArrayFixture.TryCompile(expression, version, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments("b.html", "http://www.example.com/a.html#fragment", "http://www.example.com/b.html")]
    [Arguments("", "http://www.example.com/a.html#fragment", "http://www.example.com/a.html")]
    [Arguments("#t", "mailto:info@example.com#s", "mailto:info@example.com#t")]
    [Arguments("HTTP://a/b/../c", "http://www.example.com/#f", "HTTP://a/b/../c")]
    public async Task ResolveUri_ResolvesByTheXPath40Rules(
        string href,
        string baseText,
        string expected,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show($"string(resolve-uri('{href}', '{baseText}'))")).IsEqualTo(expected);
    }

    [Test]
    public async Task ResolveUri_TheEmptySequenceAsBaseIsTheStaticBaseUri(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("string(resolve-uri('http://example.com/b', ()))")).IsEqualTo("http://example.com/b");
        await Assert.That(ArrayFixture.Code("resolve-uri('b', ())", XPathVersion.V40)).IsEqualTo("FONS0005");
    }

    [Test]
    public async Task ResolveUri_TheEmptySequenceAsBaseResolvesAgainstTheStaticBaseUri(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var function = new ResolveUriFunction(new Uri("http://example.com/dir/a.xml"), version40: true);
        using var context = new XPathEvaluationContext();

        var result = function.Call(context, [XdmSequence.Create(XdmItem.FromString("b")), XdmSequence.Empty]);

        _ = result[0].TryGetAnyUri(out var resolved);
        await Assert.That(resolved).IsEqualTo("http://example.com/dir/b");
    }

    [Test]
    [Arguments("resolve-uri('a b', 'http://example.com/')")]
    [Arguments("resolve-uri('b', 'relative/base')")]
    [Arguments("resolve-uri('b', 'http://exa mple.com/#f')")]
    public async Task ResolveUri_AnInvalidReferenceOrBaseIsStillRefused(string expression, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORG0002");
    }

    [Test]
    public async Task ResolveUri_BeforeXPath40_AFragmentInTheBaseIsRefused(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(ArrayFixture.Code("resolve-uri('b', 'http://example.com/#f')", XPathVersion.V31))
            .IsEqualTo("FORG0002");
    }
}
