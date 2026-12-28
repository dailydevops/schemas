namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The string template of XPath 4.0: fixed and variable parts between back-ticks, with three escapes.</summary>
public class XPath40StringTemplateTests
{
    [Test]
    public async Task Lex_Backtick_IsATokenInVersion40()
    {
        var lexer = new XPathLexer("`".AsSpan(), XPathVersion.V40);

        await Assert.That(lexer.Next().Kind).IsEqualTo(XPathTokenKind.Backtick);
    }

    [Test]
    public async Task Lex_Backtick_IsATokenInVersion31ForAHost()
    {
        var lexer = new XPathLexer("`".AsSpan(), XPathVersion.V31);

        await Assert.That(lexer.Next().Kind).IsEqualTo(XPathTokenKind.Backtick);
    }

    [Test]
    public async Task Lex_Backtick_IsAnErrorInVersion30()
    {
        var lexer = new XPathLexer("`".AsSpan(), XPathVersion.V30);

        await Assert.That(lexer.Next().Kind).IsEqualTo(XPathTokenKind.Error);
    }

    [Test]
    [Arguments("``", "StringTemplateExpression")]
    [Arguments("`abc`", "StringTemplateExpression(StringLiteral<Value=abc>)")]
    [Arguments("`{}`", "StringTemplateExpression")]
    [Arguments("`{ (: note :) }`", "StringTemplateExpression")]
    [Arguments(
        "`a{$x}b`",
        "StringTemplateExpression(StringLiteral<Value=a> VariableReference(x) StringLiteral<Value=b>)"
    )]
    [Arguments("`{$x}{$y}`", "StringTemplateExpression(VariableReference(x) VariableReference(y))")]
    [Arguments(
        "`{1, 2}`",
        "StringTemplateExpression(SequenceExpression(IntegerLiteral<Lexeme=1> IntegerLiteral<Lexeme=2>))"
    )]
    public async Task Parse_FixedAndVariableParts_BuildTheTemplate(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("`{{`", "StringTemplateExpression(StringLiteral<Value={>)")]
    [Arguments("`}}`", "StringTemplateExpression(StringLiteral<Value=}>)")]
    [Arguments("``` `", "StringTemplateExpression(StringLiteral<Value=` >)")]
    [Arguments("`a{{b}}c``d`", "StringTemplateExpression(StringLiteral<Value=a{b}c`d>)")]
    [Arguments(
        "`{{{$x}}}`",
        "StringTemplateExpression(StringLiteral<Value={> VariableReference(x) StringLiteral<Value=}>)"
    )]
    public async Task Parse_Escapes_AreOneCharacterInTheFixedPart(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("`{ \"}\" }`")]
    [Arguments("`{ '`' }`")]
    [Arguments("`{ \"a{b\" }`")]
    [Arguments("`{ 1 (: } ` :) }`")]
    [Arguments("`{ `{ 1 }` }`")]
    [Arguments("`{ `x{ `y{ 2 }` }` }`")]
    [Arguments("`{ map { 'a': 1 }?a }`")]
    public async Task Parse_VariablePart_MayHoldLiteralsCommentsAndTemplates(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith("StringTemplateExpression");

    [Test]
    public async Task Parse_NestedTemplate_IsAChildOfTheVariablePart() =>
        await Assert
            .That(Tree("`a{ `b{$x}` }`", XPathVersion.V40))
            .IsEqualTo(
                "StringTemplateExpression(StringLiteral<Value=a> StringTemplateExpression(StringLiteral<Value=b> VariableReference(x)))"
            );

    [Test]
    public async Task Parse_StringLiteralInAVariablePart_StaysAVariablePart() =>
        await Assert
            .That(Tree("`{ \"`\" }`", XPathVersion.V40))
            .IsEqualTo("StringTemplateExpression(StringLiteral<Value=`>)");

    [Test]
    [Arguments("`a` || 'b'")]
    [Arguments("`a` = 'a'")]
    [Arguments("`a` div 2")]
    [Arguments("string-length(`a{1}`)")]
    [Arguments("(`a`, `b`)[1]")]
    public async Task Parse_Template_ActsAsAnOperand(string text)
    {
        var tree = Tree(text, XPathVersion.V40);

        await Assert.That(tree).Contains("StringTemplateExpression");
        await Assert.That(tree).DoesNotContain("ERROR");
    }

    [Test]
    [Arguments("`a")]
    [Arguments("`a{")]
    [Arguments("`a{1")]
    [Arguments("`a{1}")]
    [Arguments("`a}b`")]
    [Arguments("`a{1 2}`")]
    [Arguments("`a{ `b }`")]
    [Arguments("`{ 'a }`")]
    [Arguments("`{ (: }`")]
    [Arguments("`{ 1 + }`")]
    public async Task Parse_MalformedTemplate_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("`a`")]
    [Arguments("`a{1}b`")]
    [Arguments("``")]
    public async Task Parse_Template_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("``", "string:")]
    [Arguments("`Goethe`", "string:Goethe")]
    [Arguments("`He said: \"I didn't.\"`", "string:He said: \"I didn't.\"")]
    [Arguments("`a{1}b`", "string:a1b")]
    [Arguments("`{}`", "string:")]
    [Arguments("`{ () }`", "string:")]
    [Arguments("`x{ () }y`", "string:xy")]
    [Arguments("`{{ {1} }}`", "string:{ 1 }")]
    [Arguments("`a``b`", "string:a`b")]
    [Arguments("`{ 'a' }{ 'b' }`", "string:ab")]
    public async Task Evaluate_FixedAndVariableParts_ConcatenateTheExpansions(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("`months: { (1, 3, 5) }.`", "string:months: 1 3 5.")]
    [Arguments("`{ (1, 'a', 2.5, true()) }`", "string:1 a 2.5 true")]
    [Arguments("`{ ('a', ()) , 'b' }`", "string:a b")]
    [Arguments("`{ [1, (2, 3)] }`", "string:1 2 3")]
    [Arguments("`{ 1 to 4 }-{ 5 to 6 }`", "string:1 2 3 4-5 6")]
    public async Task Evaluate_VariablePart_AtomizesAndJoinsWithASpace(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $g := 'Hello', $p := 'Mars' return `{ $g }, { $p }!`", "string:Hello, Mars!")]
    [Arguments("`a{ `b{ 1 + 1 }c` }d`", "string:ab2cd")]
    [Arguments("`{ \"}\" }{ '`' }`", "string:}`")]
    [Arguments("`{ \"a{b\" || 'c' }`", "string:a{bc")]
    [Arguments("`{ 1 (: } :) }`", "string:1")]
    [Arguments("`{ map { 'k': 7 }?k }`", "string:7")]
    public async Task Evaluate_NestedTemplatesAndLiterals_AreHonored(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_Template_IsAString() =>
        await Assert.That(Run("`1` instance of xs:string")).IsEqualTo("boolean:True");

    [Test]
    public async Task Evaluate_Template_FeedsAnOperator() =>
        await Assert.That(Run("`a{1}` || `{2}b`")).IsEqualTo("string:a12b");

    [Test]
    [Arguments("`a{1}b`")]
    [Arguments("``")]
    [Arguments("`{ `x` }`")]
    public async Task Infer_Template_IsExactlyOneString(string text)
    {
        _ = XPathParser.TryParse(text, XPathVersion.V40, 100, out var syntax, out _);
        var inferrer = new StaticTypeInferrer(StaticTypeEnvironment.Create(XPathStaticContext.Default));

        await Assert.That(inferrer.Infer(syntax!).ToString()).IsEqualTo("xs:string");
    }

    [Test]
    public async Task Evaluate_VariablePartWithAFunctionItem_FailsWithFOTY0013() =>
        await Assert.That(FunctionItemFixture.Code("`a{ true#0 }`", version: XPathVersion.V40)).IsEqualTo("FOTY0013");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
