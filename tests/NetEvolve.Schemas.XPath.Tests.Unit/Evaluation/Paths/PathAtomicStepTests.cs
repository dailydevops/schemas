namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Atomic values in path steps: the error code of an atomic value before the last step, and the order of the left operand.</summary>
public class PathAtomicStepTests
{
    private const string Document = "<r><a/><b/><d/><c/></r>";

    [Test]
    [Arguments("1/3")]
    [Arguments("(200)/following::*")]
    [Arguments("(10)/child::*")]
    [Arguments("(1, 2, 3)[1]/(1, 2)[last()]/'a string'")]
    [Arguments("/r/(1)/a")]
    public async Task NonFinalAtomicStep_UnderXPath40_RaisesXpty0004(string expression) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo("error:XPTY0004");

    [Test]
    [Arguments("1/3")]
    [Arguments("/r/(1)/a")]
    public async Task NonFinalAtomicStep_UnderXPath31_RaisesXpty0019(string expression) =>
        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo("error:XPTY0019");

    // The left operand of a path keeps its order and duplicates for what the right operand observes (XPath 3.1, 3.3).
    [Test]
    [Arguments("(/r/d, /r/b)/name()", "d|b")]
    [Arguments("(/r/b, /r/b)/name()", "b|b")]
    [Arguments("reverse(/r/*)/local-name()", "c|d|b|a")]
    [Arguments("reverse(/r/*)/position()", "1|2|3|4")]
    [Arguments("reverse(/r/*)/(local-name(), position())[1]", "c|d|b|a")]
    [Arguments("(/r/d, /r/b)/./name()", "b|d")]
    [Arguments("(/r/d, /r/b, /r/d)/self::*/name()", "b|d")]
    [Arguments("(/r/d, /r/b)/../name()", "r")]
    [Arguments("(/r/d, /r/b)/(.)/name()", "b|d")]
    [Arguments("/r/(d, b)/name()", "b|d")]
    public async Task LeftOperand_KeepsItsOrder_WhenTheResultIsAtomic(string expression, string expected)
    {
        foreach (var version in new[] { XPathVersion.V31, XPathVersion.V40 })
        {
            await Assert.That(Run(expression, version)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("(/r/d, /r/b)/.", 2)]
    [Arguments("(/r/d, /r/b, /r/d)/self::node()", 2)]
    public async Task NodeResult_IsStillInDocumentOrderWithoutDuplicates(string expression, int count)
    {
        var names = $"string-join(({expression})/name(), ' ')";

        await Assert.That(Run(names, XPathVersion.V40)).IsEqualTo("b d");
        await Assert.That(Run($"count({expression})", XPathVersion.V40)).IsEqualTo($"{count}");
    }

    // XPath 4.0: the value of a pipeline is the left operand of the path in the right operand.
    [Test]
    [Arguments("reverse(/r/*) -> ./local-name()", "c|d|b|a")]
    [Arguments("reverse(/r/*) -> ./position()", "1|2|3|4")]
    [Arguments("(/r/b, /r/b) -> ./name()", "b|b")]
    [Arguments("(/r/d, /r/b) -> ./self::*/name()", "b|d")]
    [Arguments("(/r/d, /r/b) -> ./.", "|")]
    [Arguments("(/r/d, /r/b) -> a", "")]
    public async Task PipelineValue_KeepsItsOrder_WhenTheResultIsAtomic(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    private static string Run(string expression, XPathVersion version)
    {
        var statics = ApiFixture.Builder().WithVersion(version).Build();
        var result = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        if (!result.Success)
        {
            return $"error:{result.Diagnostic.QName.LocalName}";
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));
        var outcome = result.Expression!.TryEvaluate(context);
        return outcome.Status == XPathEvaluationStatus.Ok
            ? ApiFixture.Render(outcome.Value)
            : $"error:{outcome.Diagnostic.QName.LocalName}";
    }
}
