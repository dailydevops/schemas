namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Lexer;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Lexer;

/// <summary>The hexadecimal, binary, and underscore-separated numeric literals of XPath 4.0.</summary>
public class XPathLexerNumericLiteralTests
{
    [Test]
    [Arguments("0xFF", "IntegerLiteral")]
    [Arguments("0xff", "IntegerLiteral")]
    [Arguments("0xDead_Beef", "IntegerLiteral")]
    [Arguments("0x0", "IntegerLiteral")]
    [Arguments("0b101", "IntegerLiteral")]
    [Arguments("0b1010_0101", "IntegerLiteral")]
    [Arguments("0b1__0", "IntegerLiteral")]
    [Arguments("1_000", "IntegerLiteral")]
    [Arguments("1__0_0", "IntegerLiteral")]
    [Arguments("1_000.000_1", "DecimalLiteral")]
    [Arguments(".0_5", "DecimalLiteral")]
    [Arguments("1_0.", "DecimalLiteral")]
    [Arguments("1_0e1_0", "DoubleLiteral")]
    [Arguments("1.5E+0_1", "DoubleLiteral")]
    [Arguments(".5_0e-1", "DoubleLiteral")]
    [Arguments("0xFF + 0b1", "IntegerLiteral Plus IntegerLiteral")]
    [Arguments("0xFF to 0xFFF", "IntegerLiteral To IntegerLiteral")]
    [Arguments("1_0 div 2_0", "IntegerLiteral Div IntegerLiteral")]
    public async Task Lex_NumericLiteralOfVersion40_IsOneToken(string text, string kinds) =>
        await Assert.That(LexerRunner.Kinds(text, XPathVersion.V40)).IsEqualTo(kinds);

    [Test]
    [Arguments("0xFF")]
    [Arguments("0xDead_Beef")]
    [Arguments("0b1010_0101")]
    [Arguments("1_000")]
    [Arguments("1_000.000_1")]
    [Arguments("1_0e1_0")]
    public async Task Lex_NumericLiteralOfVersion40_CoversTheWholeText(string text) =>
        await Assert.That(LexerRunner.Texts(text, XPathVersion.V40)).IsEqualTo(text);

    [Test]
    [Arguments("0x")]
    [Arguments("0b")]
    [Arguments("0x_FF")]
    [Arguments("0b_1")]
    [Arguments("0xFF_")]
    [Arguments("0b1_")]
    [Arguments("0xG")]
    [Arguments("0xFFG")]
    [Arguments("0b2")]
    [Arguments("0b102")]
    [Arguments("0B1")]
    [Arguments("0XFF")]
    [Arguments("1_")]
    [Arguments("1_.5")]
    [Arguments("1._5")]
    [Arguments("1.5_")]
    [Arguments(".5_")]
    [Arguments("1_e5")]
    [Arguments("1e_5")]
    [Arguments("1e5_")]
    [Arguments("1e+_5")]
    [Arguments("1_ + 2")]
    public async Task Lex_InvalidUnderscoreOrPrefixPlacementOfVersion40_IsALexicalError(string text) =>
        await Assert.That(LexerRunner.Kinds(text, XPathVersion.V40)).Contains("Error");

    [Test]
    [Arguments("0xFF")]
    [Arguments("0b101")]
    [Arguments("1_000")]
    [Arguments("1_0.5")]
    [Arguments("1.5e1_0")]
    public async Task Lex_NewNumericFormsBeforeVersion40_AreALexicalError(string text)
    {
        await Assert.That(LexerRunner.Kinds(text, XPathVersion.V20)).Contains("Error");
        await Assert.That(LexerRunner.Kinds(text, XPathVersion.V30)).Contains("Error");
        await Assert.That(LexerRunner.Kinds(text, XPathVersion.V31)).Contains("Error");
    }
}
