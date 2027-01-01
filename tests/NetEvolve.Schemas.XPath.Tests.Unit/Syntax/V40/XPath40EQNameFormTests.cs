namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems.FunctionItemFixture;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The QName literal and EQName forms of XPath 4.0 that carry white space, comments, or a prefix after a braced URI.</summary>
public class XPath40EQNameFormTests
{
    [Test]
    [Arguments("namespace-uri-from-QName( # Q{http://www.example.com/ns}local )", "string:http://www.example.com/ns")]
    [Arguments(
        "namespace-uri-from-QName( #(:improbably:)Q{http://www.example.com/ns}local )",
        "string:http://www.example.com/ns"
    )]
    [Arguments("local-name-from-QName(# \n\t a)", "string:a")]
    [Arguments("local-name-from-QName(# xs:integer)", "string:integer")]
    [Arguments("namespace-uri-from-QName(# xs:integer)", "string:http://www.w3.org/2001/XMLSchema")]
    public async Task Evaluate_WhiteSpaceAndCommentsAfterTheHash_AreAllowed(string expression, string expected) =>
        await Assert.That(Run("string(" + expression + ")", version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("#Q{http://www.example.com}ex:a ! namespace-uri-from-QName(.)", "string:http://www.example.com")]
    [Arguments("#Q{http://www.example.com}ex:a ! prefix-from-QName(.)", "string:ex")]
    [Arguments("#Q{http://www.example.com}ex:a ! local-name-from-QName(.)", "string:a")]
    [Arguments("# Q{http://www.example.com}ex:a ! prefix-from-QName(.)", "string:ex")]
    [Arguments("#Q{http://www.example.com}a ! (prefix-from-QName(.), 'none')[1]", "string:none")]
    [Arguments("#Q{ http://www.example.com }ex:a ! namespace-uri-from-QName(.)", "string:http://www.example.com")]
    [Arguments("#Q{urn:a}ex:a ! namespace-uri-from-QName(.)", "string:urn:a")]
    public async Task Evaluate_QNameLiteralWithABracedUriAndAPrefix_KeepsTheUriAndThePrefix(
        string expression,
        string expected
    ) => await Assert.That(Run("string(" + expression + ")", version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("#Q{http://example.com}name eq #Q{http://example.com}prefix:name", "boolean:True")]
    [Arguments("#Q{http://example.com/}p:alpha eq #Q{http://example.com/}q:alpha", "boolean:True")]
    [Arguments("atomic-equal(#Q{http://example.com}name, #Q{http://example.com}prefix:name)", "boolean:True")]
    [Arguments("compare(#Q{http://example.com/}p:alpha, #Q{http://example.com/}q:alpha)", "integer:0")]
    [Arguments("function-lookup(#Q{http://www.w3.org/2005/xpath-functions}fn:abs, 1)(-3)", "integer:3")]
    public async Task Evaluate_QNameLiteralWithABracedUriAndAPrefix_DoesNotResolveThePrefix(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("let $Q{www.example.com}ex:a := 12 return $Q{www.example.com}a", "integer:12")]
    [Arguments("let $Q{www.example.com}a := 12 return $Q{www.example.com}ex:a", "integer:12")]
    [Arguments("let $Q{www.example.com}a := 12 return $Q{www.example.com}other:a", "integer:12")]
    [Arguments("for $Q{www.example.com}x:a in (1, 2) return $Q{www.example.com}a", "integer:1, integer:2")]
    [Arguments("let $Q{u}a:=1 return $Q{u}a", "integer:1")]
    [Arguments("let $Q{u}a := 1 return $Q{u}a", "integer:1")]
    [Arguments("every $Q{u}p:a in (1, 2) satisfies $Q{u}a > 0", "boolean:True")]
    public async Task Evaluate_VariableNameWithABracedUri_IgnoresThePrefix(string expression, string expected) =>
        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("let $Q{www.example.com}a := 12 return $a")]
    [Arguments("let $Q{www.example.com}a := 12 return $Q{www.example.org}a")]
    public async Task Compile_VariableNameWithABracedUri_IsNotTheUnqualifiedName(string expression) =>
        await Assert.That(Code(expression, version: XPathVersion.V40)).IsEqualTo("XPST0008");

    [Test]
    [Arguments("#Q{}ex:a")]
    [Arguments("# Q{}ex:a")]
    [Arguments("#Q{ }ex:a")]
    [Arguments("let $Q{}ex:a := 1 return 1")]
    [Arguments("let $x := 1 return $Q{}ex:x")]
    public async Task Parse_PrefixWithTheEmptyBracedUri_FailsWithXPST0154(string expression)
    {
        var diagnostic = Diagnose(expression, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0154);
    }

    [Test]
    [Arguments("#Q{}a ! namespace-uri-from-QName(.)")]
    [Arguments("let $Q{}a := 1 return $a")]
    public async Task Compile_EmptyBracedUriWithoutAPrefix_StaysValid(string expression) =>
        await Assert.That(Code(expression, version: XPathVersion.V40)).IsEqualTo(string.Empty);

    [Test]
    [Arguments("local-name(element # Q{}div {})", "string:div")]
    [Arguments("local-name(element #(: c :) Q{urn:x}div {})", "string:div")]
    [Arguments("string(namespace-uri(element # Q{urn:x}div {}))", "string:urn:x")]
    [Arguments("local-name(element #Q{urn:x}p:div {})", "string:div")]
    public async Task Evaluate_ComputedConstructorNamedByAQNameLiteral_AllowsWhiteSpaceAfterTheHash(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("#Q{urn:x}p:local")]
    [Arguments("# a")]
    [Arguments("#(: c :)a")]
    [Arguments("let $Q{urn:x}p:a := 1 return $Q{urn:x}a")]
    public async Task Parse_NewForms_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("Q{urn:x}p:a")]
    [Arguments("/Q{urn:x}p:a")]
    [Arguments("Q{urn:x}p:f()")]
    [Arguments("Q{urn:x}p:f#1")]
    [Arguments("1 cast as Q{urn:x}p:t")]
    [Arguments("Q{urn:x}p:*")]
    public async Task Parse_BracedUriWithAPrefix_OutsideQNameLiteralsAndVariableNames_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("# 1")]
    [Arguments("# 'a'")]
    [Arguments("# #a")]
    [Arguments("#")]
    [Arguments("# ")]
    [Arguments("#Q{urn:x}")]
    [Arguments("#Q{urn:x}p:")]
    [Arguments("#Q{urn:x}p: a")]
    [Arguments("#Q{urn:x}1p:a")]
    public async Task Parse_InvalidQNameLiteral_InVersion40_StillFailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }
}
