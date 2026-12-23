namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Registration;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class ReviewFollowUpTests
{
    [Test]
    [Arguments("XPST0080")]
    [Arguments("XQST0012")]
    [Arguments("XQST0013")]
    [Arguments("XQST0035")]
    [Arguments("XQST0036")]
    [Arguments("XQST0075")]
    [Arguments("XQDY0027")]
    public async Task Catalog_CodeOfAppendixF_IsListed(string code) =>
        await Assert.That(XQueryErrorCatalog.All.Any(e => e.Code == code)).IsTrue();

    [Test]
    [Arguments("XPST0083")]
    [Arguments("XQDY0052")]
    [Arguments("XQST0063")]
    [Arguments("XPDY0002")]
    public async Task Catalog_CodeNotUsedOrOfTheXPathFamilies_IsNotListed(string code) =>
        await Assert.That(XQueryErrorCatalog.All.Any(e => e.Code == code)).IsFalse();

    [Test]
    public async Task Parse_ConfiguredNestingDepth_AppliesLikeInTheXPathEngine()
    {
        const string expression = "((((((((((1))))))))))";
        var context = XPathStaticContext.Default.ToBuilder().WithMaxRecursionDepth(5).Build();

        var xpath = XPathExpression.TryCompile(expression, context);
        var xquery = XQueryCompiler.TryCompile(expression, context);

        await Assert.That(xpath.Success).IsFalse();
        await Assert.That(xquery.Success).IsFalse();
        await Assert.That(xquery.Diagnostic.Code).IsEqualTo(xpath.Diagnostic.Code);
        await Assert.That(xquery.Diagnostic.Offset).IsEqualTo(xpath.Diagnostic.Offset);
        await Assert.That(XQueryCompiler.TryCompile(expression).Success).IsTrue();
    }

    [Test]
    public async Task FlworClauseParsers_HaveTheirOwnRegistry() =>
        // The for, let, and where clause parsers of the FLWOR feature (#2793); later clauses add theirs.
        await Assert.That(XQueryExtensions.FlworClauseParsers.Items.Count).IsGreaterThanOrEqualTo(3);

    [Test]
    [Arguments("\"a\r\nb\"", "a\nb")]
    [Arguments("\"a\rb\"", "a\nb")]
    [Arguments("'a\r\n\r\nb'", "a\n\nb")]
    [Arguments("\"a\nb\"", "a\nb")]
    [Arguments("\"a&#xD;b\"", "a\rb")]
    [Arguments("\"a&#xD;&#xA;b\"", "a\r\nb")]
    public async Task Literal_LineBreaks_AreNormalizedBeforeParsing(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));
}
