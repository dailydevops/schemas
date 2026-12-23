namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems.FunctionItemFixture;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The hexadecimal, binary, and underscore-separated numeric literals of XPath 4.0.</summary>
public class XPath40NumericLiteralTests
{
    [Test]
    [Arguments("0xFF", "IntegerLiteral<Lexeme=255>")]
    [Arguments("0xff", "IntegerLiteral<Lexeme=255>")]
    [Arguments("0x0", "IntegerLiteral<Lexeme=0>")]
    [Arguments("0x00_10", "IntegerLiteral<Lexeme=16>")]
    [Arguments("0xFFFF_FFFF_FFFF_FFFF_FF", "IntegerLiteral<Lexeme=4722366482869645213695>")]
    [Arguments("0b101", "IntegerLiteral<Lexeme=5>")]
    [Arguments("0b1010_0101", "IntegerLiteral<Lexeme=165>")]
    [Arguments("0b0", "IntegerLiteral<Lexeme=0>")]
    [Arguments("0b1__1", "IntegerLiteral<Lexeme=3>")]
    [Arguments("1_000", "IntegerLiteral<Lexeme=1000>")]
    [Arguments("1__0_0", "IntegerLiteral<Lexeme=100>")]
    [Arguments("1_000.000_1", "DecimalLiteral<Lexeme=1000.0001>")]
    [Arguments(".0_5", "DecimalLiteral<Lexeme=.05>")]
    [Arguments("1_0e1_0", "DoubleLiteral<Lexeme=10e10>")]
    [Arguments("1.5E+0_1", "DoubleLiteral<Lexeme=1.5E+01>")]
    [Arguments("12", "IntegerLiteral<Lexeme=12>")]
    public async Task Parse_NumericLiteral_IsANormalizedLiteralNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("0xFF")]
    [Arguments("0b101")]
    [Arguments("1_000")]
    [Arguments("1_0.5")]
    [Arguments("1e1_0")]
    [Arguments("0xFF + 1")]
    public async Task Parse_NewNumericForms_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("0x")]
    [Arguments("0b")]
    [Arguments("0x_F")]
    [Arguments("0xF_")]
    [Arguments("0b_1")]
    [Arguments("0b1_")]
    [Arguments("0b12")]
    [Arguments("0xFG")]
    [Arguments("0x1.5")]
    [Arguments("1_")]
    [Arguments("1_.5")]
    [Arguments("1._5")]
    [Arguments("1.5_")]
    [Arguments("1e_5")]
    [Arguments("1e5_")]
    [Arguments("1_ + 2")]
    public async Task Parse_InvalidUnderscorePlacement_InVersion40_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("0xFF", "integer:255")]
    [Arguments("0x7FFF_FFFF_FFFF_FFFF", "integer:9223372036854775807")]
    [Arguments("0xFFFF_FFFF_FFFF_FFFF_FF", "integer:4722366482869645213695")]
    [Arguments("0b101", "integer:5")]
    [Arguments("0b1111_1111", "integer:255")]
    [Arguments(
        "0b" + "1111111111111111111111111111111111111111111111111111111111111111",
        "integer:18446744073709551615"
    )]
    [Arguments("1_000", "integer:1000")]
    [Arguments("1_000 + 0xA + 0b1", "integer:1011")]
    [Arguments("0xFF instance of xs:integer", "boolean:True")]
    [Arguments("1_000.5 instance of xs:decimal", "boolean:True")]
    [Arguments("1_000.000_5", "decimal:1000.0005")]
    [Arguments("1_0e1_0 instance of xs:double", "boolean:True")]
    [Arguments("1_0e1 = 100", "boolean:True")]
    [Arguments("(1 to 0b11)", "integer:1, integer:2, integer:3")]
    [Arguments("0x10 div 0b100", "decimal:4")]
    [Arguments("(10, 20, 30)[0x2]", "integer:20")]
    [Arguments("(10, 20, 30)[0b11]", "integer:30")]
    [Arguments("(10, 20)[1_0]", "()")]
    [Arguments("array { 10, 20, 30 }?0x2", "integer:20")]
    public async Task Evaluate_NumericLiteral_HasTheTypeAndValueOfTheDraft(string expression, string expected) =>
        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
}
