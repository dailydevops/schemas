namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flow.TryCatch;
using NetEvolve.Schemas.XQuery.Syntax;

public class TryCatchSyntaxNodeTests
{
    [Test]
    public async Task TryCatchExpression_ExposesItsPartsAndAcceptsVisitors()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V30).Build();
        var parsed = XQueryParser.TryParse(
            "try { 1 } catch p:a | *:b { 2 } catch Q{urn:x}* { 3 }",
            out var module,
            out _,
            statics.MaxRecursionDepth,
            statics
        );
        var node = (TryCatchExpression)module!.Body;
        var visitor = new CountingVisitor();
        var resultVisitor = new CountingResultVisitor();

        node.Accept(visitor);
        var result = node.Accept(resultVisitor);

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Catches.Count).IsEqualTo(2);
        await Assert.That(node.Catches[0].Tests.Count).IsEqualTo(2);
        await Assert.That(node.Catches[0].Tests[0].Prefix).IsEqualTo("p");
        await Assert.That(node.Catches[0].Tests[0].LocalName).IsEqualTo("a");
        await Assert.That(node.Catches[0].Tests[1].AnyNamespace).IsTrue();
        await Assert.That(node.Catches[1].Tests[0].NamespaceUri).IsEqualTo("urn:x");
        await Assert.That(node.Catches[1].Tests[0].LocalName).IsNull();
        await Assert.That(node.Children.Count).IsEqualTo(3);
        await Assert.That(visitor.Visited).IsEqualTo(1);
        await Assert.That(result).IsEqualTo(1);
    }

    [Test]
    public async Task TryCatchExpression_WithAFinallyClause_ExposesItAsAChild()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build();
        var parsed = XQueryParser.TryParse(
            "try { 1 } finally { () }",
            out var module,
            out _,
            statics.MaxRecursionDepth,
            statics
        );
        var node = (TryCatchExpression)module!.Body;

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Catches.Count).IsEqualTo(0);
        await Assert.That(node.Finally).IsNotNull();
        await Assert.That(node.Children.Count).IsEqualTo(2);
    }

    private sealed class CountingVisitor : SyntaxVisitor
    {
        public int Visited { get; private set; }

        public override void VisitExtension(SyntaxNode node) => Visited++;
    }

    private sealed class CountingResultVisitor : SyntaxVisitor<int>
    {
        public override int VisitExtension(SyntaxNode node) => 1;
    }
}
