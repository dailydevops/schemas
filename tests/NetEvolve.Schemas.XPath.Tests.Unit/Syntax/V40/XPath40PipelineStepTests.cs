namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An axis step over a sequence context value applies the step to each item of the sequence (XPath 4.0 pipeline, <c>E -&gt; @id</c>).</summary>
public class XPath40PipelineStepTests
{
    private const string Document = "<r><e id=\"a\"><x>1</x><x>2</x></e><e id=\"b\"><x>3</x></e><e><y/></e></r>";

    private static string Run(string expression)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V40, out _);
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));
        try
        {
            return ApiFixture.Render(compiled!.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return $"error:{exception.Diagnostic.QName.LocalName}";
        }
    }

    [Test]
    [Arguments("string-join((/r/e -> @id) ! string(), ',')", "a,b")]
    [Arguments("count(/r/e -> @id)", "2")]
    [Arguments("count(/r/e -> x)", "3")]
    [Arguments("count(/r/e -> *)", "4")]
    [Arguments("count(/r/e -> child::x)", "3")]
    [Arguments("count(/r/e -> x/text())", "3")]
    [Arguments("string-join((/r/e -> x[. > 1]) ! string(), ',')", "2,3")]
    [Arguments("string-join((/r/e -> @id[. = 'b']) ! string(), ',')", "b")]
    [Arguments("count(/r/e -> descendant::x)", "3")]
    [Arguments("count(/r/e -> descendant-or-self::*)", "7")]
    [Arguments("count(/r/e -> ..)", "1")]
    [Arguments("count(/r/e -> .)", "3")]
    [Arguments("count(/r/e -> following-sibling::e)", "2")]
    [Arguments("count(/r/e -> @id -> .)", "2")]
    [Arguments("count(() -> @id)", "0")]
    [Arguments("count(/r/e[1] -> @id)", "1")]
    [Arguments("boolean(/r/e -> @id)", "true")]
    [Arguments("boolean(/r/e -> z)", "false")]
    public async Task Evaluate_AxisStepOverASequence_AppliesTheStepToEachItem(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2) -> @id")]
    [Arguments("(/r/e/@id, 1) -> ..")]
    public async Task Evaluate_AxisStepOverASequenceWithAnAtomicValue_RaisesXPTY0004(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo("error:XPTY0004");

    [Test]
    public async Task Evaluate_AxisStepOverASequence_ThenTheOuterFocusIsRestored() =>
        await Assert.That(Run("count(/r/e ! (. -> @id))")).IsEqualTo("2");
}
