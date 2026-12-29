namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Interop;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The version matrix of #2702 (slice 4): an imported tree behaves like a parsed one in every version.</summary>
public class XPathNavigatorImportVersionTests
{
    private const string Xml = "<r><p>10</p><p>x</p></r>";

    private static readonly string[] Expressions =
    [
        "'10' = 10",
        "string(/r/missing + 1)",
        "string(0.1 + 0.2)",
        "/r/p[1] = 10",
        "boolean((1, 2))",
        "string(1e7)",
        "string(1 div 0e0)",
        "count(/r/p | /r/p)",
    ];

    private static string Run(string expression, XPathNode root, XPathVersion version, bool compatible = false)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithXPath10Compatibility(compatible)
            .Build();

        // XPath 3.0 and later compile through the host overload only.
        var compiled =
            version == XPathVersion.V20
                ? XPathExpression.TryCompile(expression, statics)
                : XPathExpression.TryCompile(expression.AsSpan(), statics, XPathHostRequirements.None);
        if (!compiled.Success)
        {
            return $"error:{compiled.Diagnostic.Code}";
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(root));
        var outcome = compiled.Expression!.TryEvaluate(context);
        return outcome.Status == XPathEvaluationStatus.Ok
            ? ApiFixture.Render(outcome.Value)
            : $"error:{outcome.Diagnostic.Code}";
    }

    private static XPathNode Imported() => XPathNavigatorInterop.Import(NavigatorCorpus.FromXPathDocument(Xml)).Root;

    [Test]
    [Arguments(XPathVersion.V20, false)]
    [Arguments(XPathVersion.V20, true)]
    [Arguments(XPathVersion.V30, false)]
    [Arguments(XPathVersion.V31, false)]
    [Arguments(XPathVersion.V40, false)]
    public async Task ImportedTree_GivesTheResultOfTheParsedTree(XPathVersion version, bool compatible)
    {
        foreach (var expression in Expressions)
        {
            await Assert
                .That(expression + " -> " + Run(expression, Imported(), version, compatible))
                .IsEqualTo(expression + " -> " + Run(expression, ApiFixture.Load(Xml), version, compatible));
        }
    }

    [Test]
    [Arguments("'10' = 10")]
    [Arguments("string(/r/missing + 1)")]
    [Arguments("string(0.1 + 0.2)")]
    public async Task CompatibilityMode_DiffersOverAnImportedTree(string expression) =>
        await Assert
            .That(Run(expression, Imported(), XPathVersion.V20, compatible: true))
            .IsNotEqualTo(Run(expression, Imported(), XPathVersion.V20));

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task PublicCompile_OfALaterVersion_GivesXP0001_ForAnImportedAndANativeTree(XPathVersion version)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();
        var compiled = XPathExpression.TryCompile("count(/r/p)", statics);

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).EndsWith("XP0001");
    }

    [Test]
    [Arguments(XPathVersion.V20, false)]
    [Arguments(XPathVersion.V20, true)]
    [Arguments(XPathVersion.V31, false)]
    public async Task Union_AcrossTwoImports_IsStable_AndAUnionInOneImportIsInDocumentOrder(
        XPathVersion version,
        bool compatible
    )
    {
        var first = Imported();

        // Nodes of one tree: document order without duplicates.
        const string InOrder = "string-join(/r/p[2] | /r/p[1] | /r/p[1], ',')";
        await Assert
            .That(Run(InOrder, first, version, compatible))
            .IsEqualTo(Run(InOrder, ApiFixture.Load(Xml), version, compatible));

        // Nodes of two trees are never the same node: the union keeps both copies, in a stable order.
        var a = new XPathQName("", "a");
        var b = new XPathQName("", "b");
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithXPath10Compatibility(compatible)
            .WithVariable(a)
            .WithVariable(b)
            .Build();

        string Union(XPathNode x, XPathNode y)
        {
            const string Expression = "concat(count($a/r/p | $b/r/p), ':', string-join(($a/r/p | $b/r/p), ','))";
            var compiled =
                version == XPathVersion.V20
                    ? XPathExpression.TryCompile(Expression, statics)
                    : XPathExpression.TryCompile(Expression.AsSpan(), statics, XPathHostRequirements.None);
            using var context = new XPathEvaluationContext();
            context.Variables.Set(a, XdmItem.FromNode(x));
            context.Variables.Set(b, XdmItem.FromNode(y));
            var outcome = compiled.Expression!.TryEvaluate(context);
            return outcome.Status == XPathEvaluationStatus.Ok
                ? ApiFixture.Render(outcome.Value)
                : $"error:{outcome.Diagnostic.Code}";
        }

        var second = Imported();
        var one = Union(first, second);
        await Assert.That(one).StartsWith("4:");
        await Assert.That(Union(first, second)).IsEqualTo(one);
        await Assert.That(Union(first, first)).StartsWith("2:");
    }

    [Test]
    public async Task FnDoc_OverAnImportedTree_IsDeniedLikeOverANativeTree_BecauseNoResolverIsSet()
    {
        const string Expression = "doc('urn:example:other')";

        var imported = Run(Expression, Imported(), XPathVersion.V20);
        var native = Run(Expression, ApiFixture.Load(Xml), XPathVersion.V20);

        await Assert.That(imported).StartsWith("error:");
        await Assert.That(imported).IsEqualTo(native);
    }

    [Test]
    public async Task Evaluation_WithACancelledToken_FailsOverAnImportedTree_LikeOverANativeTree()
    {
        using var cancelled = new System.Threading.CancellationTokenSource();
        await cancelled.CancelAsync();

        string Evaluate(XPathNode root)
        {
            var compiled = XPathExpression.TryCompile("count(//p)", XPathStaticContext.Default);
            using var context = new XPathEvaluationContext { CancellationToken = cancelled.Token };
            context.SetContextItem(XdmItem.FromNode(root));
            var outcome = compiled.Expression!.TryEvaluate(context);
            return outcome.Status == XPathEvaluationStatus.Ok ? "ok" : $"error:{outcome.Diagnostic.Code}";
        }

        await Assert.That(Evaluate(Imported())).IsEqualTo(Evaluate(ApiFixture.Load(Xml)));
    }
}
