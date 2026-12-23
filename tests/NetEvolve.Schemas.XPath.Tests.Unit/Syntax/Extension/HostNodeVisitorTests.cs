namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Subsets;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

public class HostNodeVisitorTests
{
    private static HostNode Host() =>
        new(
            new SourceSpan(0, 3),
            new IntegerLiteral(new SourceSpan(0, 1), "1"),
            new HostNode(new SourceSpan(1, 1), new StringLiteral(new SourceSpan(1, 1), "x"))
        );

    private sealed class Recorder : SyntaxVisitor
    {
        public List<string> Seen { get; } = [];

        public override void VisitIntegerLiteral(IntegerLiteral node) => Seen.Add("int");

        public override void VisitStringLiteral(StringLiteral node) => Seen.Add("string");
    }

    private sealed class Counter : SyntaxVisitor<int>
    {
        public override int VisitIntegerLiteral(IntegerLiteral node) => 1;
    }

    private sealed class Overriding : SyntaxVisitor<string>
    {
        public override string? VisitExtension(SyntaxNode node) => "host:" + node.Children.Count;
    }

    [Test]
    public async Task Visitor_ForeignNode_VisitsTheChildrenInSourceOrder()
    {
        var recorder = new Recorder();

        Host().Accept(recorder);

        await Assert.That(recorder.Seen).IsEquivalentTo(["int", "string"]);
    }

    [Test]
    public async Task ResultVisitor_ForeignNode_ReturnsTheDefaultAndVisitsChildren()
    {
        var counter = new Counter();

        var result = Host().Accept(counter);

        await Assert.That(result).IsEqualTo(0);
    }

    [Test]
    public async Task ResultVisitor_ForeignNode_CanBeOverridden() =>
        await Assert.That(Host().Accept(new Overriding())).IsEqualTo("host:2");

    [Test]
    public async Task StaticTypeInferrer_ForeignNode_ReportsAnyItems()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();
        var inferrer = new StaticTypeInferrer(StaticTypeEnvironment.Create(statics));

        var type = inferrer.Infer(Host());

        await Assert.That(type.ToString()).IsEqualTo("item()*");
    }

    [Test]
    public async Task SubsetChecker_ForeignNode_IsRejectedWithoutThrowing()
    {
        var accepted = XPathSubsetChecker.Selector.Accepts(Host(), out var violation);

        await Assert.That(accepted).IsFalse();
        await Assert.That(violation.Message).IsNotEmpty();
    }

    [Test]
    public async Task Parser_ForeignNodeInsideATree_IsNotTouched()
    {
        _ = XPathParser.TryParse("1 + 2", out var expression, out _);

        await Assert.That(expression).IsNotNull();
        await Assert.That(new HostNode(expression!.Location, expression).Children[0]).IsSameReferenceAs(expression);
    }
}
