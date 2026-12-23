namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Lexer;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The wildcard <c>Q{uri}*</c> (URIQualifiedStar) of XPath 3.0, 3.1, and 4.0.</summary>
public class UriQualifiedStarTests
{
    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task Lex_BracedWildcard_IsOneToken(XPathVersion version)
    {
        await Assert.That(LexerRunner.Kinds("Q{urn:x}*", version)).IsEqualTo("BracedWildcard");
        await Assert.That(LexerRunner.Kinds("Q{}*", version)).IsEqualTo("BracedWildcard");
        await Assert
            .That(LexerRunner.Kinds("$d/Q{urn:x}* + 1", version))
            .IsEqualTo("Dollar Name Slash BracedWildcard Plus IntegerLiteral");
        await Assert.That(LexerRunner.Texts("a/Q{ urn:x }*", version)).IsEqualTo("a|/|Q{ urn:x }*");
    }

    [Test]
    public async Task Lex_BracedWildcard_InVersion20_IsALexicalError() =>
        await Assert.That(LexerRunner.Kinds("Q{urn:x}*", XPathVersion.V20)).Contains("Error");

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task Parse_BracedWildcard_IsAnAnyLocalNameTestWithTheUri(XPathVersion version)
    {
        await Assert
            .That(Tree("child::Q{urn:x}*", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=AnyLocalName,NamespaceUri=urn:x>)");
        await Assert.That(Tree("Q{urn:x}*", version)).IsEqualTo(Tree("child::Q{urn:x}*", version));
        await Assert.That(Tree("Q{ urn:x }*", version)).IsEqualTo(Tree("Q{urn:x}*", version));
        await Assert
            .That(Tree("@Q{urn:x}*", version))
            .IsEqualTo("AxisStep<Axis=Attribute>(NameTest<Kind=AnyLocalName,NamespaceUri=urn:x>)");
        await Assert
            .That(Tree("Q{}*", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=AnyLocalName,NamespaceUri=>)");
        await Assert.That(Tree("$d/Q{urn:x}*[1]", version)).Contains("NameTest<Kind=AnyLocalName,NamespaceUri=urn:x>");
        await Assert.That(Tree("a//Q{urn:x}*", version)).Contains("NameTest<Kind=AnyLocalName,NamespaceUri=urn:x>");
    }

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task Parse_BracedWildcard_StaysApartFromTheNameAndTheMultiplication(XPathVersion version)
    {
        await Assert
            .That(Tree("Q{urn:x}local", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=QualifiedName,LocalName=local,NamespaceUri=urn:x>)");
        await Assert.That(Tree("2 * 3", version)).Contains("ArithmeticExpression");
        await Assert.That(Tree("$d/Q{urn:x}* * 2", version)).Contains("ArithmeticExpression");
    }

    [Test]
    [Arguments("Q{urn:x}*")]
    [Arguments("Q{}*")]
    [Arguments("$d/Q{urn:x}*")]
    public async Task Parse_BracedWildcard_InVersion20_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V20).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task Parse_BracedWildcardWithSeparatedStar_FailsWithXPST0003(XPathVersion version)
    {
        await Assert.That(Diagnose("Q{urn:x} *", version).QName).IsEqualTo(XPathErrorCodes.XPST0003);
        await Assert.That(Diagnose("Q{urn:x}(: c :)*", version).QName).IsEqualTo(XPathErrorCodes.XPST0003);
        await Assert.That(Diagnose("Q{urn:x", version).QName).IsEqualTo(XPathErrorCodes.XPST0003);
        await Assert.That(Diagnose("Q{a{b}*", version).QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    // The tree of AxisFixture: a(@id, @p:lang) holds b1, b2 (holding i), and p:e, with p bound to urn:p.
    [Test]
    [Arguments(XPathVersion.V30, "Q{urn:p}*", "a", "e")]
    [Arguments(XPathVersion.V31, "Q{urn:p}*", "a", "e")]
    [Arguments(XPathVersion.V40, "Q{urn:p}*", "a", "e")]
    [Arguments(XPathVersion.V30, "child::Q{urn:p}*", "a", "e")]
    [Arguments(XPathVersion.V31, "Q{}*", "a", "b1 b2")]
    [Arguments(XPathVersion.V40, "Q{}*", "a", "b1 b2")]
    [Arguments(XPathVersion.V30, "Q{}*", "doc", "a")]
    [Arguments(XPathVersion.V30, "Q{urn:none}*", "a", "()")]
    [Arguments(XPathVersion.V31, "Q{urn:none}*", "a", "()")]
    [Arguments(XPathVersion.V40, "Q{urn:none}*", "a", "()")]
    [Arguments(XPathVersion.V30, "Q{ urn:p }*", "a", "e")]
    [Arguments(XPathVersion.V30, "@Q{}*", "a", "id")]
    [Arguments(XPathVersion.V31, "@Q{urn:p}*", "a", "lang")]
    [Arguments(XPathVersion.V40, "@Q{urn:p}*", "a", "lang")]
    [Arguments(XPathVersion.V30, "attribute::Q{}*", "a", "id")]
    [Arguments(XPathVersion.V30, "descendant::Q{}*", "doc", "a b1 b2 i")]
    [Arguments(XPathVersion.V31, "descendant-or-self::Q{urn:p}*", "doc", "e")]
    [Arguments(XPathVersion.V40, "//Q{urn:p}*", "a", "e")]
    [Arguments(XPathVersion.V30, "//Q{}*", "a", "a b1 b2 i")]
    [Arguments(XPathVersion.V31, "Q{}*/Q{}*", "doc", "b1 b2")]
    [Arguments(XPathVersion.V30, "Q{}*[position() = 2]", "a", "b2")]
    [Arguments(XPathVersion.V31, "Q{}*[position() = 2]", "a", "b2")]
    [Arguments(XPathVersion.V40, "Q{}*[position() = 2]", "a", "b2")]
    [Arguments(XPathVersion.V30, "Q{}*[Q{}*]", "a", "b2")]
    [Arguments(XPathVersion.V31, "Q{urn:p}*[1]", "a", "e")]
    [Arguments(XPathVersion.V40, "Q{urn:p}*[2]", "a", "()")]
    [Arguments(XPathVersion.V30, "Q{}*[last()]", "a", "b2")]
    [Arguments(XPathVersion.V40, "(Q{}*, Q{urn:p}*)", "a", "b1 b2 e")]
    public async Task Evaluate_BracedWildcard_SelectsEveryNodeInTheNamespace(
        XPathVersion version,
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context, version)).IsEqualTo(expected);

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task Evaluate_BracedWildcardInTheReservedXmlnsNamespace_FailsWithXQST0070(XPathVersion version)
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Run("Q{http://www.w3.org/2000/xmlns/}*", "a", version)
        );

        await Assert.That(failure.Message).Contains("XQST0070");
    }

    private static string Run(string expression, string context, XPathVersion version)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var parseDiagnostic))
        {
            throw new InvalidOperationException(parseDiagnostic.Code);
        }

        var statics = PathFixture.Statics.ToBuilder().WithVersion(version).Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                PathFixture.Registry(),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var evaluation = PathFixture.NewContext();
        evaluation.SetContextItem(NetEvolve.Schemas.XPath.Xdm.Values.XdmItem.FromNode(PathFixture.Node(context)));
        return PathFixture.Render(compiled!.Evaluate(evaluation));
    }
}
