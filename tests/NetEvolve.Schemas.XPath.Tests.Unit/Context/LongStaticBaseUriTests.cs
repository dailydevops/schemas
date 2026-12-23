namespace NetEvolve.Schemas.XPath.Tests.Unit.Context;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

#pragma warning disable CA2234 // The text overload is under test.
/// <summary>
/// A static base URI given as text keeps a length beyond the limit of <see cref="Uri"/> (net9 and .NET Framework) (#1985).
/// </summary>
public class LongStaticBaseUriTests
{
    private static readonly string LongBase = "http://example.test/" + new string('a', 70_000) + "/s.sch";

    private static string Evaluate(string expression, XPathStaticContext statics)
    {
        using var context = new XPathEvaluationContext();
        var result = XPathExpression.Compile(expression, statics).Evaluate(context);
        return result.Count == 1 && result[0].TryGetString(out var text) ? text! : string.Empty;
    }

    private static XPathStaticContext Statics(string? baseUri) =>
        XPathStaticContext.Default.ToBuilder().WithBaseUri(baseUri).Build();

    [Test]
    public async Task StaticBaseUri_GivesTheText() =>
        await Assert.That(Evaluate("string(static-base-uri())", Statics(LongBase))).IsEqualTo(LongBase);

    [Test]
    public async Task ResolveUri_ResolvesAgainstTheText() =>
        await Assert
            .That(Evaluate("string(resolve-uri('b.xml'))", Statics(LongBase)))
            .IsEqualTo(LongBase.Replace("s.sch", "b.xml", StringComparison.Ordinal));

    [Test]
    public async Task ToBuilder_KeepsTheText() =>
        await Assert
            .That(Evaluate("string(static-base-uri())", Statics(LongBase).ToBuilder().Build()))
            .IsEqualTo(LongBase);

    [Test]
    public async Task WithBaseUri_TextWithoutAScheme_IsNoStaticBaseUri() =>
        await Assert.That(Evaluate("string(static-base-uri())", Statics("/dir/s.sch"))).IsEqualTo(string.Empty);

    [Test]
    public async Task WithBaseUri_ShortText_GivesTheUri()
    {
        var statics = Statics("http://example.test/s.sch");

        await Assert.That(statics.BaseUri).IsEqualTo(new Uri("http://example.test/s.sch"));
    }

    [Test]
    public async Task WithBaseUri_NullLiteral_ClearsTheBase()
    {
        var statics = Statics(LongBase).ToBuilder().WithBaseUri(null).Build();

        await Assert.That(Evaluate("string(static-base-uri())", statics)).IsEqualTo(string.Empty);
    }
}
