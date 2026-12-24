namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>Parameter names in typed function types of XPath 4.0: <c>TypedFunctionParam ::= ("$" EQName "as")? SequenceType</c>.</summary>
public class XPath40TypedFunctionParameterNameTests
{
    private const string One = "SequenceType<Occurrence=ExactlyOne>";
    private const string Numeric = "(AtomicType(xs:numeric))";

    [Test]
    [Arguments(
        "$f instance of fn($n as xs:numeric) as xs:numeric",
        "InstanceOfExpression(VariableReference(f) "
            + One
            + "(TypedFunctionTest(n "
            + One
            + Numeric
            + " "
            + One
            + Numeric
            + ")))"
    )]
    [Arguments(
        "$f instance of function($n as xs:numeric) as xs:numeric",
        "InstanceOfExpression(VariableReference(f) "
            + One
            + "(TypedFunctionTest(n "
            + One
            + Numeric
            + " "
            + One
            + Numeric
            + ")))"
    )]
    [Arguments(
        "$f instance of fn($a as xs:numeric, xs:numeric, $c as xs:numeric) as xs:numeric",
        "InstanceOfExpression(VariableReference(f) "
            + One
            + "(TypedFunctionTest(a "
            + One
            + Numeric
            + " "
            + One
            + Numeric
            + " c "
            + One
            + Numeric
            + " "
            + One
            + Numeric
            + ")))"
    )]
    public async Task Parse_NamedParameters_BuildsTheNames(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$f instance of function(xs:numeric) as xs:numeric")]
    [Arguments("$f instance of function(xs:numeric, xs:string) as xs:numeric")]
    [Arguments("$f instance of function() as xs:numeric")]
    public async Task Parse_UnnamedParameters_AreUnchangedFromVersion31(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));

    [Test]
    [Arguments("$f instance of function($n as xs:numeric) as xs:numeric")]
    [Arguments("$f instance of function(xs:numeric, $n as xs:numeric) as xs:numeric")]
    public async Task Parse_NamedParameters_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$f instance of fn($n as xs:numeric, $n as xs:string) as xs:numeric")]
    [Arguments("$f instance of fn($n as xs:numeric, xs:string, $n as xs:string) as xs:numeric")]
    public async Task Parse_DuplicateParameterName_FailsWithXQST0039(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XQST0039);
    }

    [Test]
    [Arguments("$f instance of fn($n) as xs:numeric")]
    [Arguments("$f instance of fn($ as xs:numeric) as xs:numeric")]
    [Arguments("$f instance of fn($n as) as xs:numeric")]
    public async Task Parse_MalformedParameterName_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }
}
