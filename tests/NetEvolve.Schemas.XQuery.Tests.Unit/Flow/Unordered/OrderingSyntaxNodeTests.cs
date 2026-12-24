namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Unordered;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flow.Pragma;
using NetEvolve.Schemas.XQuery.Flow.Unordered;
using NetEvolve.Schemas.XQuery.Syntax;

public class OrderingSyntaxNodeTests
{
    [Test]
    [Arguments("ordered { 1 }", true)]
    [Arguments("unordered { 1 }", false)]
    public async Task OrderingExpression_ExposesItsOperandAndAcceptsVisitors(string query, bool ordered)
    {
        var parsed = XQueryParser.TryParse(query, out var module, out _, XPathStaticContext.Default.MaxRecursionDepth);
        var node = (OrderingExpression)module!.Body;
        var visitor = new CountingVisitor();
        var resultVisitor = new CountingResultVisitor();

        node.Accept(visitor);
        var result = node.Accept(resultVisitor);

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Ordered).IsEqualTo(ordered);
        await Assert.That(node.Children.Count).IsEqualTo(1);
        await Assert.That(visitor.Visited).IsEqualTo(1);
        await Assert.That(result).IsEqualTo(1);
    }

    [Test]
    public async Task PragmaExpression_ExposesItsPragmasAndOperandAndAcceptsVisitors()
    {
        var parsed = XQueryParser.TryParse(
            "(# local:a content #) (# xs:b #) { 1 }",
            out var module,
            out _,
            XPathStaticContext.Default.MaxRecursionDepth
        );
        var node = (PragmaExpression)module!.Body;
        var visitor = new CountingVisitor();
        var resultVisitor = new CountingResultVisitor();

        node.Accept(visitor);
        var result = node.Accept(resultVisitor);

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Pragmas.Count).IsEqualTo(2);
        await Assert.That(node.Pragmas[0].Prefix).IsEqualTo("local");
        await Assert.That(node.Pragmas[0].LocalName).IsEqualTo("a");
        await Assert.That(node.Children.Count).IsEqualTo(1);
        await Assert.That(visitor.Visited).IsEqualTo(1);
        await Assert.That(result).IsEqualTo(1);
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
