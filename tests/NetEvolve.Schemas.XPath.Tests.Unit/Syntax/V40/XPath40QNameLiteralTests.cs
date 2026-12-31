namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems.FunctionItemFixture;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The QName literals (<c>#xs:integer</c>, <c>#Q{uri}local</c>) and marked names (<c>#a</c>) of XPath 4.0.</summary>
public class XPath40QNameLiteralTests
{
    [Test]
    [Arguments("#xs:integer", "QNameLiteral(xs:integer)")]
    [Arguments("#a", "QNameLiteral(a)")]
    [Arguments("#Q{urn:x}local", "QNameLiteral(Q{urn:x}local)")]
    [Arguments("#Q{}local", "QNameLiteral(Q{}local)")]
    [Arguments("# a", "QNameLiteral(a)")]
    [Arguments("#(: note :)a", "QNameLiteral(a)")]
    [Arguments("# Q{urn:x}local", "QNameLiteral(Q{urn:x}local)")]
    [Arguments("#Q{urn:x}p:local", "QNameLiteral(Q{urn:x}local)")]
    [Arguments("#div", "QNameLiteral(div)")]
    [Arguments("#if", "QNameLiteral(if)")]
    public async Task Parse_QNameLiteral_IsALiteralNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("#a = #a")]
    [Arguments("(#a, #b)")]
    [Arguments("f(#a)")]
    [Arguments("#a ! 1")]
    public async Task Parse_QNameLiteralInsideAnExpression_Succeeds(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).DoesNotStartWith("ERROR");

    [Test]
    [Arguments("#xs:integer")]
    [Arguments("#a")]
    [Arguments("#Q{urn:x}local")]
    [Arguments("(#a, 1)")]
    public async Task Parse_QNameLiteral_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("#")]
    [Arguments("#1")]
    [Arguments("#a:")]
    [Arguments("#:a")]
    [Arguments("##a")]
    [Arguments("#'a'")]
    public async Task Parse_InvalidQNameLiteral_InVersion40_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("#xs:integer", "kind:QName")]
    [Arguments("#a", "kind:QName")]
    [Arguments("#Q{urn:x}local", "kind:QName")]
    [Arguments("#xs:integer instance of xs:QName", "boolean:True")]
    [Arguments("#a instance of xs:QName", "boolean:True")]
    [Arguments("string(local-name-from-QName(#xs:integer))", "string:integer")]
    [Arguments("string(namespace-uri-from-QName(#xs:integer))", "string:http://www.w3.org/2001/XMLSchema")]
    [Arguments("string(prefix-from-QName(#xs:integer))", "string:xs")]
    [Arguments("string(local-name-from-QName(#a))", "string:a")]
    [Arguments("string(namespace-uri-from-QName(#a))", "string:")]
    [Arguments("empty(prefix-from-QName(#a))", "boolean:True")]
    [Arguments("string(local-name-from-QName(#Q{urn:x}local))", "string:local")]
    [Arguments("string(namespace-uri-from-QName(#Q{urn:x}local))", "string:urn:x")]
    [Arguments("empty(prefix-from-QName(#Q{urn:x}local))", "boolean:True")]
    [Arguments("#xs:integer eq #Q{http://www.w3.org/2001/XMLSchema}integer", "boolean:True")]
    [Arguments("#a eq #b", "boolean:False")]
    [Arguments("#a eq #Q{}a", "boolean:True")]
    [Arguments("#a eq #Q{urn:x}a", "boolean:False")]
    [Arguments("string(#xs:integer)", "string:xs:integer")]
    public async Task Evaluate_QNameLiteral_IsAnXsQName(string expression, string expected) =>
        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("#nope:name")]
    [Arguments("(1, #nope:name)")]
    public async Task Compile_QNameLiteralWithAnUnboundPrefix_FailsWithXPST0081(string expression) =>
        await Assert.That(Code(expression, version: XPathVersion.V40)).IsEqualTo("XPST0081");

    [Test]
    public async Task Compile_MarkedNameWithoutPrefix_NeverNeedsABinding() =>
        await Assert.That(Code("#nope", version: XPathVersion.V40)).IsEqualTo(string.Empty);
}
