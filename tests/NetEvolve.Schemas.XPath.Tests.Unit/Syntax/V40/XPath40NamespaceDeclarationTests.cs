namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems.FunctionItemFixture;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The namespace declarations before the expression of XPath 4.0:
/// <c>XPath ::= DefaultElementNamespaceDecl? (NamespaceDecl ";")* Expr</c>.
/// </summary>
public class XPath40NamespaceDeclarationTests
{
    [Test]
    [Arguments("declare namespace a = 'urn:x'; a:b", "NamespaceDeclarationsExpression")]
    [Arguments("declare namespace a = 'urn:x'; declare namespace b = 'urn:y'; a:b", "NamespaceDeclarationsExpression")]
    [Arguments("declare default element namespace 'urn:x'; b", "NamespaceDeclarationsExpression")]
    [Arguments(
        "declare default element namespace 'urn:x'; declare namespace a = 'urn:y'; a:b",
        "NamespaceDeclarationsExpression"
    )]
    [Arguments("declare namespace a = \"urn:x\" ; 1 + 2", "NamespaceDeclarationsExpression")]
    [Arguments("declare\n namespace\ta = 'urn:x'\n;\n(1, 2)", "NamespaceDeclarationsExpression")]
    public async Task Parse_Declarations_ProduceADeclarationsNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith(expected);

    [Test]
    public async Task Parse_Declaration_KeepsTheBodyAsTheOnlyChild() =>
        await Assert
            .That(Tree("declare namespace a = 'urn:x'; $v", XPathVersion.V40))
            .IsEqualTo("NamespaceDeclarationsExpression(VariableReference(v))");

    [Test]
    [Arguments("declare namespace a = 'urn:x'; a:b")]
    [Arguments("declare default element namespace 'urn:x'; b")]
    [Arguments("declare namespace a = 'urn:x'; 1")]
    public async Task Parse_Declarations_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("declare namespace a = 'urn:x'")]
    [Arguments("declare namespace a = 'urn:x';")]
    [Arguments("declare namespace a 'urn:x'; 1")]
    [Arguments("declare namespace = 'urn:x'; 1")]
    [Arguments("declare namespace a = urn:x; 1")]
    [Arguments("declare namespace a:b = 'urn:x'; 1")]
    [Arguments("declare namespace a = 'urn:x' 1")]
    [Arguments("declare default element namespace; 1")]
    [Arguments("declare default element namespace 'urn:x' 1")]
    [Arguments("declare default function namespace 'urn:x'; 1")]
    [Arguments("declare default namespace 'urn:x'; 1")]
    [Arguments("declare variable $a := 1; $a")]
    [Arguments("declare default element namespace 'urn:x'; declare default element namespace 'urn:y'; 1")]
    [Arguments("declare namespace a = 'urn:x'; declare default element namespace 'urn:y'; 1")]
    [Arguments("declare namespace")]
    [Arguments("1; 2")]
    [Arguments("(declare namespace a = 'urn:x'; 1)")]
    public async Task Parse_MalformedOrMisplacedDeclarations_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("declare", "Step")]
    [Arguments("declare/namespace", "PathExpression")]
    [Arguments("declare + 1", "ArithmeticExpression")]
    [Arguments("declare default", "ERROR")]
    public async Task Parse_NamesThatSpellTheKeywords_StayNameTests(string text, string expectedStart)
    {
        var tree = Tree(text, XPathVersion.V40);

        await Assert.That(tree).Contains(expectedStart == "Step" ? "NameTest" : expectedStart);
        await Assert.That(tree).DoesNotContain("NamespaceDeclarationsExpression");
    }

    [Test]
    [Arguments("declare namespace a = 'urn:x'; string(namespace-uri-from-QName(#a:b))", "string:urn:x")]
    [Arguments(
        "declare namespace a = 'urn:x'; declare namespace b = 'urn:y'; string-join((namespace-uri-from-QName(#a:b), namespace-uri-from-QName(#b:b)), '|')",
        "string:urn:x|urn:y"
    )]
    [Arguments("declare namespace a = 'urn:x'; 1 + 2", "integer:3")]
    public async Task Evaluate_PrefixDeclaration_BindsThePrefixInTheExpression(string expression, string expected) =>
        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_PrefixDeclaration_OverridesTheStaticContext() =>
        // The fixture binds xs to the XML Schema namespace.
        await Assert
            .That(
                Run(
                    "declare namespace xs = 'urn:other'; string(namespace-uri-from-QName(#xs:integer))",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("string:urn:other");

    [Test]
    public async Task Evaluate_WithoutDeclaration_KeepsTheStaticContext() =>
        await Assert
            .That(Run("string(namespace-uri-from-QName(#xs:integer))", version: XPathVersion.V40))
            .IsEqualTo("string:http://www.w3.org/2001/XMLSchema");

    [Test]
    public async Task Evaluate_PrefixDeclaration_TakesEffectForFunctionAndTypeNames() =>
        await Assert
            .That(
                Run(
                    "declare namespace f = 'http://www.w3.org/2005/xpath-functions'; "
                        + "declare namespace t = 'http://www.w3.org/2001/XMLSchema'; "
                        + "f:count((1, 2)) instance of t:integer",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("boolean:True");

    [Test]
    public async Task Compile_PrefixDeclaration_LeavesOtherPrefixesUnbound() =>
        await Assert
            .That(Code("declare namespace a = 'urn:x'; #nope:name", version: XPathVersion.V40))
            .IsEqualTo("XPST0081");

    [Test]
    public async Task Compile_PrefixWithoutDeclaration_FailsWithXPST0081() =>
        await Assert.That(Code("#a:b", version: XPathVersion.V40)).IsEqualTo("XPST0081");

    [Test]
    public async Task Evaluate_DefaultElementNamespaceDeclaration_OverridesTheStaticContext() =>
        await Assert
            .That(
                Run(
                    "declare default element namespace 'urn:e'; string(namespace-uri-from-QName(xs:QName('local')))",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("string:urn:e");

    [Test]
    [Arguments("declare namespace a = 'urn:x'; declare namespace a = 'urn:y'; 1")]
    [Arguments("declare namespace a = 'urn:x'; declare namespace a = 'urn:x'; 1")]
    public async Task Compile_DuplicatePrefix_FailsWithXQST0033(string expression) =>
        await Assert.That(Code(expression, version: XPathVersion.V40)).IsEqualTo("XQST0033");

    [Test]
    [Arguments("declare namespace xmlns = 'urn:x'; 1")]
    [Arguments("declare namespace xml = 'urn:x'; 1")]
    [Arguments("declare namespace a = 'http://www.w3.org/XML/1998/namespace'; 1")]
    [Arguments("declare namespace a = 'http://www.w3.org/2000/xmlns/'; 1")]
    [Arguments("declare default element namespace 'http://www.w3.org/2000/xmlns/'; 1")]
    public async Task Compile_ReservedPrefixOrNamespace_FailsWithXQST0070(string expression) =>
        await Assert.That(Code(expression, version: XPathVersion.V40)).IsEqualTo("XQST0070");

    [Test]
    public async Task Evaluate_DeclarationsDoNotChangeTheCallersStaticContext()
    {
        _ = Run("declare namespace xs = 'urn:other'; 1", version: XPathVersion.V40);

        await Assert
            .That(Run("string(namespace-uri-from-QName(#xs:integer))", version: XPathVersion.V40))
            .IsEqualTo("string:http://www.w3.org/2001/XMLSchema");
    }
}
