namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class NamespaceAxisTests
{
    [Test]
    [Arguments("namespace::*")]
    [Arguments("/namespace::node()")]
    [Arguments("(1, 2)/namespace::a")]
    public async Task Compile_NamespaceAxis_IsTheStaticErrorXPST0003(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("/*/namespace-node()")]
    [Arguments("namespace-node()")]
    [Arguments("$a//namespace-node()[1]")]
    public async Task Compile_StepToNamespaceNodes_IsTheStaticErrorXQST0134(string query)
    {
        var compiled = XQueryCompiler.TryCompile("declare variable $a external; " + query, version: XQueryVersion.V30);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XQST0134");
    }

    [Test]
    [Arguments("$a/child::namespace-node()")]
    [Arguments("$a instance of namespace-node()")]
    public async Task Compile_NamespaceNodeTestElsewhere_StillCompiles(string query) =>
        await Assert
            .That(
                XQueryCompiler.TryCompile("declare variable $a external; " + query, version: XQueryVersion.V30).Success
            )
            .IsTrue();

    [Test]
    public async Task Compile_ElementNamedNamespace_StillCompiles() =>
        await Assert.That(XQueryCompiler.TryCompile("namespace").Success).IsTrue();

    [Test]
    public async Task Compile_XPathNamespaceAxis_StillCompiles() =>
        await Assert.That(XPathExpression.TryCompile("namespace::*", XPathStaticContext.Default).Success).IsTrue();

    [Test]
    [Arguments("for $n in <r xmlns:p=\"u\"/> return $n/namespace::p ! string()", "u")]
    [Arguments("for $n in <r xmlns:p=\"u\"/> return count($n/namespace::p)", "1")]
    [Arguments("for $n in <r xmlns:p=\"u\"/> return count($n/namespace::q)", "0")]
    [Arguments("for $n in <r xmlns:p=\"u\"/> return count($n/namespace::*[. = 'u'])", "1")]
    [Arguments("for $n in <r xmlns:p=\"u\"/> return count($n/namespace-node()[. = 'u'])", "1")]
    public async Task Evaluate_NamespaceAxisUnderVersion40_SelectsTheNamespacesInScope(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Compile_NamespaceAxisBelowVersion40_IsStillTheStaticErrorXPST0003(XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile("<r xmlns:p=\"u\"/>/namespace::p", version: level);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("count(<r/>/namespace::xml)", "1")]
    [Arguments("for $e in element a { <r/>/namespace::xml } return count($e/namespace::*)", "1")]
    [Arguments("for $e in element a { <r xmlns:p=\"u\"/>/namespace::* } return count($e/namespace::*)", "2")]
    public async Task Evaluate_ImplicitXmlNamespaceNode_IsNamespaceContentOfAnElement(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("element a { \"t\", <r/>/namespace::xml }", "XQTY0024")]
    [Arguments("document { <r/>/namespace::xml }", "XPTY0004")]
    public async Task Evaluate_ImplicitXmlNamespaceNode_FollowsTheRulesOfNamespaceContent(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((string.Empty, code));
}
