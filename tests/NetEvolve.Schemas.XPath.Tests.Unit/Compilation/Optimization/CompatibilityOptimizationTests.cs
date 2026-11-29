namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.Optimization;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compatibility;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using static OptimizationFixture;

/// <summary>
/// The rewrites of the optimizer also apply in XPath 1.0 compatibility mode, the default of the Schematron binding: a call whose arguments
/// the mode cannot change is a plain call, and the operators of the mode over literals are folded.
/// </summary>
public class CompatibilityOptimizationTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithXPath10Compatibility(true)
        .Build();

    [Test]
    [Arguments("exists(//x)", "true")]
    [Arguments("empty(//x)", "false")]
    [Arguments("exists(//y)", "false")]
    public async Task ExistsAndEmpty_UnderCompatibility_LimitThePathToOneNode(string expression, string expected)
    {
        var root = Compile(expression, XPathOptimizations.All, Statics).Root;

        await Assert.That(root).IsTypeOf<CallNode>();
        await Assert.That(((PathNode)((CallNode)root).Arguments[0]).Limit).IsEqualTo(1);
        await Assert.That(Run(expression, XPathOptimizations.All, new ChildrenTree(10), Statics)).IsEqualTo(expected);
    }

    [Test]
    public async Task CountComparison_UnderCompatibility_CapsThePath()
    {
        var root = Compile("count(//x) <= 1", XPathOptimizations.All, Statics).Root;
        var comparison = (CompatibilityGeneralComparisonNode)root;

        await Assert.That(((PathNode)((CallNode)comparison.Left).Arguments[0]).Limit).IsEqualTo(2);
        await Assert
            .That(Run("count(//x) <= 1", XPathOptimizations.All, new ChildrenTree(10), Statics))
            .IsEqualTo("false");
    }

    [Test]
    public async Task Call_WithAParameterOfOneItem_KeepsTheCompatibilityNode()
    {
        var root = Compile("number(//x)", XPathOptimizations.All, Statics).Root;

        await Assert.That(root).IsTypeOf<CompatibilityCallNode>();
    }

    [Test]
    [Arguments("-1", -1.0)]
    [Arguments("1 + 2", 3.0)]
    [Arguments("-(2 * 3)", -6.0)]
    public async Task Arithmetic_OverLiteralsUnderCompatibility_FoldsToOneNumber(string expression, double expected)
    {
        var root = Compile(expression, XPathOptimizations.All, Statics).Root;

        await Assert.That(root).IsTypeOf<ConstantNode>();
        await Assert.That(((ConstantNode)root).Value[0].TryGetDouble(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    public async Task Comparison_OverLiteralsUnderCompatibility_FoldsToOneBoolean()
    {
        await Assert.That(Compile("1 < 2", XPathOptimizations.All, Statics).Root).IsTypeOf<ConstantNode>();
        await Assert.That(Run("1 < 2", XPathOptimizations.All, new ChildrenTree(2), Statics)).IsEqualTo("true");
    }

    [Test]
    public async Task Fold_DynamicErrorUnderCompatibility_StaysAnErrorOfTheEvaluation()
    {
        await Assert.That(Compile("1 idiv 0", XPathOptimizations.All, Statics).Root).IsNotTypeOf<ConstantNode>();
        await Assert.That(Run("1 idiv 0", XPathOptimizations.All, new ChildrenTree(2), Statics)).IsEqualTo("FOAR0001");
    }
}
