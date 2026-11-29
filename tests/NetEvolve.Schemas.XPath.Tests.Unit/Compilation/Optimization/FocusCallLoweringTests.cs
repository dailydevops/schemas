namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.Optimization;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static OptimizationFixture;

/// <summary>The built-in position(), last(), true() and false() are lowered to direct nodes; a host function of the same name still wins.</summary>
public class FocusCallLoweringTests
{
    [Test]
    public async Task Lower_BuiltInPositionAndLast_BecomeFocusNodes()
    {
        await Assert.That(Compile("position()", XPathOptimizations.All).Root).IsTypeOf<FocusPositionNode>();
        await Assert.That(Compile("last()", XPathOptimizations.All).Root).IsTypeOf<FocusSizeNode>();
    }

    [Test]
    [Arguments("true()", true)]
    [Arguments("false()", false)]
    public async Task Lower_BuiltInTrueAndFalse_BecomeConstants(string expression, bool expected)
    {
        var root = Compile(expression, XPathOptimizations.All).Root as ConstantNode;

        await Assert.That(root).IsNotNull();
        await Assert.That(root!.Value[0].TryGetBoolean(out var value) && value == expected).IsTrue();
    }

    [Test]
    [Arguments("position()")]
    [Arguments("last()")]
    public async Task FocusNode_WithoutAContextItem_RaisesXPDY0002(string expression)
    {
        var compiled = Compile(expression, XPathOptimizations.All);
        using var context = new XPathEvaluationContext();

        var failure = Assert.Throws<NetEvolve.Schemas.XPath.Errors.XPathException>(() => compiled.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task HostFunction_NamedPosition_StillOverridesTheBuiltIn()
    {
        var name = new XPathQName(ApiFixture.FunctionNamespace, "position");
        var statics = ApiFixture
            .Builder()
            .WithLibrary(new XPathFunctionLibrary("host", [new ConstantFunction(name, 0, 0, 100)]))
            .Build();

        await Assert.That(ApiFixture.Run("position()", null, statics)).IsEqualTo("100");
        await Assert.That(Compile("position()", XPathOptimizations.All, statics).Root).IsNotTypeOf<FocusPositionNode>();
    }
}
