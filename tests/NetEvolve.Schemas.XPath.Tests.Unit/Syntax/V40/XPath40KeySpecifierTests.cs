namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The literal, context value, and variable key specifiers of the lookup operator under XPath 4.0.</summary>
public class XPath40KeySpecifierTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .Build();

    [Test]
    [Arguments("$m?'a'")]
    [Arguments("$m?\"a\"")]
    [Arguments("$m?1.5")]
    [Arguments("$m?1e0")]
    [Arguments("$m?.")]
    [Arguments("$m?$k")]
    [Arguments("?'a'")]
    [Arguments("?1.5")]
    [Arguments("?.")]
    [Arguments("?$k")]
    [Arguments("$m?#a")]
    [Arguments("$m?#xs:a")]
    [Arguments("$m?#Q{u}a")]
    [Arguments("?#a")]
    [Arguments("?#xs:a")]
    [Arguments("?#Q{u}a")]
    public async Task Parse_KeySpecifier_InVersion40_Succeeds(string text) =>
        await Assert.That(XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out _, out _)).IsTrue();

    [Test]
    [Arguments("$m?'a'")]
    [Arguments("$m?1.5")]
    [Arguments("$m?1e0")]
    [Arguments("$m?.")]
    [Arguments("$m?$k")]
    [Arguments("?'a'")]
    [Arguments("?.")]
    [Arguments("?$k")]
    [Arguments("$m?#a")]
    [Arguments("$m?#xs:a")]
    [Arguments("$m?#Q{u}a")]
    [Arguments("?#a")]
    [Arguments("?#xs:a")]
    [Arguments("?#Q{u}a")]
    public async Task Parse_KeySpecifier_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("map { 'a': 1, 'b': 2 }?'a'", "integer:1")]
    [Arguments("map { 'a': 1, 'b': 2 }?\"b\"", "integer:2")]
    [Arguments("map { 1.5: 'x' }?1.5", "string:x")]
    [Arguments("let $k := 'a' return map { 'a': 1 }?$k", "integer:1")]
    [Arguments("let $k := ('a', 'b') return map { 'a': 1, 'b': 2 }?$k", "integer:1, integer:2")]
    [Arguments("'b' ! map { 'a': 1, 'b': 2 }?.", "integer:2")]
    [Arguments("let $k := 2 return [10, 20, 30]?$k", "integer:20")]
    [Arguments("2 ! [10, 20, 30]?.", "integer:20")]
    [Arguments("map { #a: 1, #b: 2 }?#b", "integer:2")]
    [Arguments("map { #xs:a: 1 }?#xs:a", "integer:1")]
    [Arguments("map { #Q{u}a: 1 }?#Q{u}a", "integer:1")]
    [Arguments("map { #xs:a: 1 }?#Q{http://www.w3.org/2001/XMLSchema}a", "integer:1")]
    public async Task Evaluate_BinaryLookup_WithTheNewKeyForms(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map { 'a': 1, 'b': 2 } ! ?'a'", "integer:1")]
    [Arguments("map { 'a': 1, 'b': 2 } ! ?\"b\"", "integer:2")]
    [Arguments("map { 1.5: 'x' } ! ?1.5", "string:x")]
    [Arguments("let $k := 'a' return map { 'a': 1 } ! ?$k", "integer:1")]
    [Arguments("let $k := 2 return [10, 20, 30] ! ?$k", "integer:20")]
    [Arguments("(map { 'a': 1 }, map { 'a': 2 }) ! ?'a'", "integer:1, integer:2")]
    [Arguments("map { #a: 1 } ! ?#a", "integer:1")]
    [Arguments("map { #xs:a: 1 } ! ?#xs:a", "integer:1")]
    [Arguments("map { #Q{u}a: 1 } ! ?#Q{u}a", "integer:1")]
    public async Task Evaluate_UnaryLookup_WithTheNewKeyForms(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    private static string Run(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                Statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled!.Evaluate(context));
    }
}
