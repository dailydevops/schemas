namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;
using static NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams.HostSeamFixture;

public class HostNodeOpacityTests
{
    [Test]
    public async Task Infer_HostNodeOverAnInteger_IsItemStarNotTheTypeOfItsChild()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V30).WithStaticTyping().Build();
        var inferrer = new StaticTypeInferrer(StaticTypeEnvironment.Create(context), null);

        var type = inferrer.Infer(new HostNode(Span, Parse("1")));

        await Assert.That(type.ToString()).IsEqualTo("item()*");
    }

    [Test]
    public async Task Infer_HostNodeAsOperand_IsNotRejectedAsAStaticTypeError()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V30).WithStaticTyping().Build();
        var tree = new ArithmeticExpression(
            Span,
            ArithmeticOperator.Add,
            new HostNode(Span, Parse("'text'")),
            Parse("1")
        );

        var result = Compile(tree, context);

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task Optimize_ArithmeticOverHostNode_KeepsTheHostNodeAndDoesNotFoldAcrossIt()
    {
        var tree = new ArithmeticExpression(Span, ArithmeticOperator.Add, new HostNode(Span, Parse("1")), Parse("2"));

        var result = Compile(tree);

        var root = result.Expression!.Compiled.Root;
        await Assert.That(root).IsNotTypeOf<NetEvolve.Schemas.XPath.Api.ConstantNode>();
        await Assert.That(root.GetType().Name).IsEqualTo("ArithmeticNode");
        await Assert.That(Run(result)).IsEqualTo("3");
    }

    [Test]
    public async Task Optimize_ExistsOverHostNode_KeepsTheCallAndEvaluatesTheHostNodeOnce()
    {
        var call = new FunctionCall(Span, Name("fn", "exists"), [new HostNode(Span, Parse("(1, 2)"))]);

        var result = Compile(call);

        var root = (CallNode)result.Expression!.Compiled.Root;
        var host = (HostResultNode)root.Arguments[0];
        await Assert.That(Run(result)).IsEqualTo("true");
        await Assert.That(host.Evaluations).IsEqualTo(1);
    }

    [Test]
    public async Task Optimize_IfOverHostCondition_KeepsTheConditional()
    {
        var tree = new IfExpression(Span, new HostNode(Span, Parse("fn:true()")), Parse("'yes'"), Parse("'no'"));

        var result = Compile(tree);

        await Assert.That(result.Expression!.Compiled.Root).IsNotTypeOf<NetEvolve.Schemas.XPath.Api.ConstantNode>();
        await Assert.That(Run(result)).IsEqualTo("yes");
    }
}
