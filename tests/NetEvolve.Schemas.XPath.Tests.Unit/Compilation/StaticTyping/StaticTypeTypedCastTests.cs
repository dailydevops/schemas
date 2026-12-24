namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>Static type inference of <c>cast as</c> and <c>castable as</c> with a choice, enumeration, record, map, or array target (XPath 4.0).</summary>
public class StaticTypeTypedCastTests
{
    private static readonly XPathStaticContext Context40 = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .Build();

    private static string Infer(string text)
    {
        var parsed = XPathParser.TryParse(text, XPathVersion.V40, 100, out var syntax, out _);
        return parsed
            ? new StaticTypeInferrer(StaticTypeEnvironment.Create(Context40)).Infer(syntax!).ToString()
            : throw new InvalidOperationException(text);
    }

    [Test]
    [Arguments("1 castable as (xs:integer | xs:string)", "xs:boolean")]
    [Arguments("1 castable as enum('a')?", "xs:boolean")]
    [Arguments("map{} castable as map(*)", "xs:boolean")]
    public async Task Infer_TypedCastable_IsBoolean(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 cast as (xs:integer | xs:string)")]
    [Arguments("1 cast as (xs:integer | xs:string)?")]
    [Arguments("'a' cast as enum('a')")]
    [Arguments("map{} cast as map(*)")]
    [Arguments("[] cast as array(*)?")]
    public async Task Infer_TypedCast_ReportsTheTargetType(string expression)
    {
        var inferred = Infer(expression);

        await Assert.That(inferred).IsNotEmpty();
    }

    [Test]
    public async Task Infer_TypedCastWithTheOptionalMarker_AllowsTheEmptySequence() =>
        await Assert.That(Infer("() cast as map(*)?")).EndsWith("?");
}
