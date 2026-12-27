namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.DirectOther;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.DirectOther;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The syntax node of a direct comment or processing instruction and the limits of its evaluation.</summary>
public class DirectOtherSyntaxTests
{
    [Test]
    [Arguments("<!--a b-->", "Comment", null, "a b")]
    [Arguments("<?t  a b?>", "ProcessingInstruction", "t", "a b")]
    [Arguments("<?t?>", "ProcessingInstruction", "t", "")]
    public async Task Parse_Constructor_ExposesItsPartsAndAcceptsVisitors(
        string query,
        string kind,
        string? target,
        string content
    )
    {
        var parsed = XQueryParser.TryParse(query, out var module, out _, XPathStaticContext.Default.MaxRecursionDepth);
        var node = (DirectOtherExpression)module!.Body;
        var visitor = new CountingVisitor();
        var resultVisitor = new CountingResultVisitor();

        node.Accept(visitor);
        var result = node.Accept(resultVisitor);

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Kind).IsEqualTo(System.Enum.Parse<DirectOtherKind>(kind));
        await Assert.That(node.Target).IsEqualTo(target);
        await Assert.That(node.Content).IsEqualTo(content);
        await Assert.That(node.Children.Count).IsEqualTo(0);
        await Assert.That(visitor.Visited).IsEqualTo(1);
        await Assert.That(result).IsEqualTo(1);
    }

    [Test]
    [Arguments("for $i in 1 to 100 return <!--a-->")]
    [Arguments("for $i in 1 to 100 return <?t a?>")]
    public async Task Constructor_ExceedingTheWorkBudget_StopsTheEvaluation(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query);
        await Assert.That(compiled.Success).IsTrue();

        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(20) };
        var failure = Assert.Throws<XPathException>(() => compiled.Program!.Evaluate(context));
        await Assert.That(failure.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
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
