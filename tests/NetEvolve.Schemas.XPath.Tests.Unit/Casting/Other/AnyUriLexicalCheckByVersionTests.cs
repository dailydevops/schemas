namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Other;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>
/// A string is a valid <c>xs:anyURI</c> in XPath 4.0, which follows XSD 1.1 (QT4 cases <c>K2-SeqExprCast-210a</c>, <c>422a</c>, <c>423a</c>, <c>424a</c>,
/// and <c>505a</c>); XPath 2.0, 3.0, and 3.1 keep the lexical check of the cast (FORG0001).
/// </summary>
public class AnyUriLexicalCheckByVersionTests
{
    private const string Escape = "'http://www.example.com/file%GF.html'";

    [Test]
    [Arguments("'%gg'")]
    [Arguments(Escape)]
    [Arguments("':/cut.jpg'")]
    [Arguments("':/images/cut.png'")]
    [Arguments("':/'")]
    [Arguments("'%'")]
    [Arguments("'%4'")]
    public async Task V40_AStringWithoutALexicalCheck_IsAnAnyUri(string literal, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(literal);

        foreach (
            var form in new[]
            {
                $"{literal} cast as xs:anyURI",
                $"xs:anyURI({literal})",
                $"xs:untypedAtomic({literal}) cast as xs:anyURI",
                $"xs:anyURI#1({literal})",
            }
        )
        {
            await Assert
                .That(
                    FunctionItemFixture.Run(
                        $"let $u := ({form}) return $u instance of xs:anyURI and string($u) eq {literal}",
                        version: XPathVersion.V40
                    )
                )
                .IsEqualTo("boolean:True");
        }

        await Assert
            .That(FunctionItemFixture.Run($"{literal} castable as xs:anyURI", version: XPathVersion.V40))
            .IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task EarlierVersions_AMalformedString_IsFORG0001(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var literal in new[] { "'%gg'", Escape, "':/cut.jpg'", "':/'", "'%'" })
        {
            await Assert
                .That(FunctionItemFixture.Code($"{literal} cast as xs:anyURI", version: version))
                .IsEqualTo("FORG0001");
            await Assert
                .That(FunctionItemFixture.Code($"xs:anyURI({literal})", version: version))
                .IsEqualTo("FORG0001");
            await Assert
                .That(FunctionItemFixture.Run($"{literal} castable as xs:anyURI", version: version))
                .IsEqualTo("boolean:False");
        }
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task EveryVersion_AWellFormedString_IsAnAnyUriWithCollapsedWhitespace(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                FunctionItemFixture.Run(
                    "string('  http://example.com/a  b ' cast as xs:anyURI) eq 'http://example.com/a b'",
                    version: version
                )
            )
            .IsEqualTo("boolean:True");
    }

    [Test]
    public async Task FunctionConversion_V40_OfAnUntypedValue_HasNoLexicalCheck(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                FunctionItemFixture.Run(
                    "string((function($u as xs:anyURI) as xs:anyURI { $u })(xs:untypedAtomic('%gg'))) eq '%gg'",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("boolean:True");
    }

    // The public API compiles XPath 2.0 only, so the flag stays off there and the check of the cast stays on.
    [Test]
    public async Task PublicApi_XPath20_KeepsTheLexicalCheck(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        var expression = XPathExpression.Compile("'%gg' cast as xs:anyURI", statics);
        using var context = new XPathEvaluationContext();

        var result = expression.TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(context.Xsd11Floating).IsFalse();
    }
}
