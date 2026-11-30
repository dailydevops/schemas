namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Api.ApiFixture;

/// <summary>
/// The default collation of the static context (#1576): the builder sets it, a collation-aware function without a collation argument,
/// the comparison operators, and <c>fn:default-collation</c> use it, and a call that names a collation keeps that collation.
/// </summary>
public class DefaultCollationTests
{
    private const string Uri = HostCollations.CaseBlindUri;
    private const string CodepointUri = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private const string Document = "<r><a>x</a><b g=\"Y\">y</b></r>";

    private static readonly Uri BaseUri = new("http://example.com/collations/doc.xml");

    [Test]
    public async Task DefaultCollationUri_WithoutOne_IsTheCodepointCollation()
    {
        await Assert.That(XPathStaticContext.Default.DefaultCollationUri).IsEqualTo(CodepointUri);
        await Assert.That(Run("default-collation()")).IsEqualTo(CodepointUri);
    }

    [Test]
    public async Task WithDefaultCollation_SetsTheUri_AndToBuilderKeepsIt()
    {
        var statics = Host().WithDefaultCollation(Uri).Build();

        await Assert.That(statics.DefaultCollationUri).IsEqualTo(Uri);
        await Assert.That(statics.ToBuilder().Build().DefaultCollationUri).IsEqualTo(Uri);
        await Assert.That(Run("default-collation()", null, statics.ToBuilder().Build())).IsEqualTo(Uri);
    }

    [Test]
    public async Task WithDefaultCollation_ResolvesARelativeUriAgainstTheBaseUri_WhateverTheOrderOfTheCalls()
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithDefaultCollation("case-blind")
            .WithCollation(new HostCollations.CaseBlind())
            .WithBaseUri(BaseUri)
            .Build();

        await Assert.That(statics.DefaultCollationUri).IsEqualTo(Uri);
    }

    [Test]
    public async Task WithDefaultCollation_AnUnknownUri_IsFOCH0002AtBuild()
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithDefaultCollation("http://example.com/unknown");

        var exception = await Assert.That(() => builder.Build()).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName.LocalName).IsEqualTo("FOCH0002");
    }

    [Test]
    public async Task WithDefaultCollation_NullOrEmpty_IsRejected()
    {
        await Assert
            .That(() => XPathStaticContext.Default.ToBuilder().WithDefaultCollation(null!))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => XPathStaticContext.Default.ToBuilder().WithDefaultCollation(string.Empty))
            .Throws<ArgumentException>();
    }

    [Test]
    [Arguments("contains('Hello', 'ELL')", "true")]
    [Arguments("starts-with('Hello', 'HE')", "true")]
    [Arguments("ends-with('Hello', 'LO')", "true")]
    [Arguments("substring-before('abCDef', 'cd')", "ab")]
    [Arguments("substring-after('abCDef', 'cd')", "ef")]
    [Arguments("compare('a', 'A')", "0")]
    [Arguments("index-of(('a', 'B', 'b', 'c'), 'b')", "2|3")]
    [Arguments("distinct-values(('a', 'A', 'b', 'B', 'c'))", "a|b|c")]
    [Arguments("deep-equal(('a', 'b'), ('A', 'B'))", "true")]
    [Arguments("max(('b', 'A', 'C'))", "C")]
    [Arguments("min(('b', 'a', 'C'))", "a")]
    [Arguments("contains-token('x Foo y', 'foo')", "true")]
    public async Task Functions_WithoutACollationArgument_UseTheDefaultCollation(string expression, string expected)
    {
        await Assert.That(Run(expression, null, Host().WithDefaultCollation(Uri).Build())).IsEqualTo(expected);
    }

    [Test]
    [Arguments("contains('Hello', 'ELL', '" + CodepointUri + "')", "false")]
    [Arguments("compare('a', 'A', '" + CodepointUri + "')", "1")]
    [Arguments("max(('b', 'A', 'C'), '" + CodepointUri + "')", "b")]
    public async Task Functions_WithACollationArgument_KeepThatCollation(string expression, string expected)
    {
        await Assert.That(Run(expression, null, Host().WithDefaultCollation(Uri).Build())).IsEqualTo(expected);
    }

    [Test]
    [Arguments("'a' eq 'A'", "true")]
    [Arguments("'a' ne 'A'", "false")]
    [Arguments("'a' lt 'A'", "false")]
    [Arguments("'a' le 'A'", "true")]
    [Arguments("'a' ge 'A'", "true")]
    [Arguments("'a' gt 'B'", "false")]
    [Arguments("'a' lt 'B'", "true")]
    [Arguments("'a' = 'A'", "true")]
    [Arguments("'a' != 'A'", "false")]
    [Arguments("'a' < 'B'", "true")]
    [Arguments("('x', 'a') = 'A'", "true")]
    [Arguments("xs:anyURI('a') eq 'A'", "true")]
    [Arguments("xs:untypedAtomic('a') = 'A'", "true")]
    [Arguments("xs:untypedAtomic('a') = xs:untypedAtomic('A')", "true")]
    [Arguments("1 = 1", "true")]
    [Arguments("/r/a = 'X'", "true")]
    [Arguments("/r/a = /r/b", "false")]
    [Arguments("/r/b/@g = /r/b", "true")]
    [Arguments("/r/a < 'Y'", "true")]
    [Arguments("/r/b/@g != 'y'", "false")]
    public async Task ComparisonOperators_UseTheDefaultCollation(string expression, string expected)
    {
        await Assert.That(Run(expression, Document, Host().WithDefaultCollation(Uri).Build())).IsEqualTo(expected);
    }

    [Test]
    [Arguments("'a' = 'A'", "true")]
    [Arguments("'a' != 'A'", "false")]
    [Arguments("/r/a = 'X'", "true")]
    public async Task ComparisonOperators_InCompatibilityMode_UseTheDefaultCollation(string expression, string expected)
    {
        var statics = Host().WithDefaultCollation(Uri).WithXPath10Compatibility(true).Build();

        await Assert.That(Run(expression, Document, statics)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("'a' eq 'A'", "false")]
    [Arguments("'a' = 'A'", "false")]
    [Arguments("/r/a = 'X'", "false")]
    [Arguments("default-collation()", CodepointUri)]
    public async Task WithoutADefaultCollation_TheCodepointCollationStays(string expression, string expected)
    {
        await Assert.That(Run(expression, Document, Host().Build())).IsEqualTo(expected);
    }

    private static XPathStaticContext.Builder Host() => Builder().WithCollation(new HostCollations.CaseBlind());

}
