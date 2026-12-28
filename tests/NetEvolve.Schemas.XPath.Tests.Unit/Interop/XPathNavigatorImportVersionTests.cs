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
}
