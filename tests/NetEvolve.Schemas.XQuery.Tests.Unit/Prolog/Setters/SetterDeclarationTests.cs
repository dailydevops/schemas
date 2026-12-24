namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Setters;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class SetterDeclarationTests
{
    [Test]
    [Arguments("declare boundary-space strip; 1")]
    [Arguments("declare boundary-space preserve; 1")]
    [Arguments("declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; 1")]
    [Arguments("declare base-uri \"http://example.com/\"; 1")]
    [Arguments("declare construction strip; 1")]
    [Arguments("declare construction preserve; 1")]
    [Arguments("declare ordering ordered; 1")]
    [Arguments("declare ordering unordered; 1")]
    [Arguments("declare default order empty greatest; 1")]
    [Arguments("declare default order empty least; 1")]
    [Arguments("declare copy-namespaces preserve, inherit; 1")]
    [Arguments("declare copy-namespaces preserve, no-inherit; 1")]
    [Arguments("declare copy-namespaces no-preserve, inherit; 1")]
    [Arguments("declare copy-namespaces no-preserve,no-inherit; 1")]
    [Arguments("declare option local:o \"v\"; 1")]
    public async Task Setter_EveryForm_IsAcceptedAndLeavesTheBodyAlone(string query) =>
        await Assert.That(Run(query)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare boundary-space keep; 1")]
    [Arguments("declare boundary-space; 1")]
    [Arguments("declare boundary-space strip 1")]
    [Arguments("declare construction; 1")]
    [Arguments("declare construction keep; 1")]
    [Arguments("declare ordering; 1")]
    [Arguments("declare ordering sorted; 1")]
    [Arguments("declare default order; 1")]
    [Arguments("declare default order empty; 1")]
    [Arguments("declare default order greatest; 1")]
    [Arguments("declare default order empty first; 1")]
    [Arguments("declare default collation; 1")]
    [Arguments("declare default collation http://example.com/; 1")]
    [Arguments("declare base-uri; 1")]
    [Arguments("declare base-uri 1; 1")]
    [Arguments("declare copy-namespaces preserve; 1")]
    [Arguments("declare copy-namespaces preserve inherit; 1")]
    [Arguments("declare copy-namespaces preserve, strip; 1")]
    [Arguments("declare copy-namespaces inherit, preserve; 1")]
    [Arguments("declare option; 1")]
    [Arguments("declare option local:o; 1")]
    [Arguments("declare option local:o 1; 1")]
    [Arguments("declare default; 1")]
    public async Task Setter_NotInTheGrammar_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("declare base-uri \"http://x/%2\"; 1")]
    [Arguments("declare default collation \"%zz\"; 1")]
    public async Task UriLiteral_NotInTheLexicalSpaceOfAnyUri_RaisesXQST0046(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0046");

    [Test]
    [Arguments("declare default collation \"\"; 1")]
    [Arguments("declare default collation \"collation/unknown\"; 1")]
    public async Task DefaultCollation_NotRegistered_RaisesXQST0038(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0038");

    [Test]
    public async Task DefaultCollation_Declared_IsTheDefaultCollationOfTheBody() =>
        await Assert
            .That(
                Run(
                    "declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; default-collation()"
                )
            )
            .IsEqualTo(("http://www.w3.org/2005/xpath-functions/collation/codepoint", string.Empty));

    [Test]
    public async Task BaseUri_Relative_IsResolvedAgainstTheBaseUriOfTheCallersContext()
    {
        var caller = XPathStaticContext.Default.ToBuilder().WithBaseUri(new Uri("http://example.com/a/")).Build();

        var result = XQueryCompiler.TryCompile("declare base-uri \"b/c\"; string(static-base-uri())", caller);

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(result.Program!.Evaluate(context))).IsEqualTo("http://example.com/a/b/c");
    }

    [Test]
    [Arguments("/b", "http://example.com/b")]
    [Arguments("//other.example/x", "http://other.example/x")]
    [Arguments("../c", "http://example.com/c")]
    [Arguments("", "http://example.com/a/")]
    [Arguments("file:///tmp/x", "file:///tmp/x")]
    public async Task BaseUri_RelativeReference_IsResolvedLikeAUriReference(string declared, string expected)
    {
        var caller = XPathStaticContext.Default.ToBuilder().WithBaseUri(new Uri("http://example.com/a/")).Build();

        var result = XQueryCompiler.TryCompile($"declare base-uri \"{declared}\"; string(static-base-uri())", caller);

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(result.Program!.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    public async Task BaseUri_Absolute_ReplacesTheBaseUriOfTheCallersContext()
    {
        var caller = XPathStaticContext.Default.ToBuilder().WithBaseUri(new Uri("http://example.com/a/")).Build();

        var result = XQueryCompiler.TryCompile(
            "declare base-uri \"http://other.example/\"; string(static-base-uri())",
            caller
        );

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(result.Program!.Evaluate(context))).IsEqualTo("http://other.example/");
    }

    [Test]
    public async Task DefaultFunctionNamespace_Empty_MeansNoNamespaceForUnprefixedFunctions()
    {
        await Assert.That(Run("declare default function namespace \"\"; count(1)").Code).IsEqualTo("XPST0017");
        await Assert.That(Run("declare default function namespace \"\"; fn:count(1)")).IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task OptionDeclaration_OutputOption_IsParsedAndIgnored()
    {
        var query =
            "declare namespace output = \"http://www.w3.org/2010/xslt-xquery-serialization\"; declare option output:indent \"yes\"; declare option output:method \"xml\"; 1 + 1";

        await Assert.That(Run(query)).IsEqualTo(("2", string.Empty));
    }

    [Test]
    public async Task OptionDeclaration_PrefixDeclaredAnywhereInThePrologBeforeTheOptions_IsInScope() =>
        await Assert
            .That(
                Run(
                    "declare namespace a = \"urn:a\"; declare default element namespace \"urn:e\"; declare option a:one \"1\"; declare option local:two \"2\"; 1"
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task OptionDeclaration_UnprefixedName_RaisesXPST0081() =>
        await Assert
            .That(Run("declare default element namespace \"urn:e\"; declare option o \"v\"; 1").Code)
            .IsEqualTo("XPST0081");

    [Test]
    public async Task DefaultsOfTheLanguage_WithoutDeclarations_DoNotRaiseAnything() =>
        await Assert.That(Run("1 to 3")).IsEqualTo(("1 2 3", string.Empty));

    [Test]
    public async Task DefaultElementAndFunctionNamespace_Together_AreNoDuplicate() =>
        await Assert
            .That(Run("declare default element namespace \"urn:a\"; declare default function namespace \"urn:b\"; 1"))
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task PrologError_IsRaisedBeforeTheBodyIsRead()
    {
        var result = XQueryCompiler.TryCompile("declare boundary-space strip; declare boundary-space preserve; )");

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XQST0068");
    }

    [Test]
    public async Task PrologError_PointsAtTheOffendingDeclaration()
    {
        const string query = "declare boundary-space strip; declare boundary-space preserve; 1";

        var result = XQueryCompiler.TryCompile(query);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XQST0068");
        await Assert
            .That(result.Diagnostic.Offset)
            .IsEqualTo(query.IndexOf("declare boundary-space preserve", StringComparison.Ordinal));
    }
}
