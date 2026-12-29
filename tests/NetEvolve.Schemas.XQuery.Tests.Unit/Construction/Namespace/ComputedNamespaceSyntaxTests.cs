#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Namespace;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace.NamespaceTestSupport;

/// <summary>The syntax node of the computed namespace constructor, and the URI values the string cases do not reach.</summary>
public class ComputedNamespaceSyntaxTests
{
    [Test]
    [Arguments("namespace p {\"urn:x\"}", 1)]
    [Arguments("namespace {\"p\"} {\"urn:x\"}", 2)]
    public async Task Expression_Children_AreVisitedByBothVisitors(string query, int children)
    {
        var body = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30).Program!.Module.Body;
        var expression = (ComputedNamespaceExpression)body;
        var visitor = new Counter();
        var resultVisitor = new ResultCounter();

        expression.Accept(visitor);
        _ = expression.Accept(resultVisitor);

        await Assert.That(expression.Children.Count).IsEqualTo(children);
        await Assert.That(visitor.Literals).IsEqualTo(children);
        await Assert.That(resultVisitor.Literals).IsEqualTo(children);
    }

    [Test]
    public async Task Constructor_WithAnAnyUriValue_UsesItsText() =>
        await Assert.That(Eval("namespace p {xs:anyURI(\"urn:x\")}")).IsEqualTo(("ns:p=urn:x", string.Empty));

    [Test]
    public async Task Constructor_WithANonStringUri_RaisesXPTY0004() =>
        await Assert.That(Eval("namespace p {1}")).IsEqualTo((string.Empty, "XPTY0004"));

    private sealed class Counter : SyntaxVisitor
    {
        public int Literals { get; private set; }

        public override void VisitStringLiteral(StringLiteral node) => Literals++;
    }

    private sealed class ResultCounter : SyntaxVisitor<int>
    {
        public int Literals { get; private set; }

        public override int VisitStringLiteral(StringLiteral node) => ++Literals;
    }
}
