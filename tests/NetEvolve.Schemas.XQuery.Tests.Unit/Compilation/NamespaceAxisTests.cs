namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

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
}
