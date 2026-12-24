namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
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
    public async Task Compile_ElementNamedNamespace_StillCompiles() =>
        await Assert.That(XQueryCompiler.TryCompile("namespace").Success).IsTrue();

    [Test]
    public async Task Compile_XPathNamespaceAxis_StillCompiles() =>
        await Assert.That(XPathExpression.TryCompile("namespace::*", XPathStaticContext.Default).Success).IsTrue();
}
