namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Characterization of the results of paths whose last step carries a predicate that compares a node with a literal (#999). The
/// expected values were recorded on the implementation that runs every predicate through the list pipeline and the generic
/// comparison node; a faster execution of such predicates must deliver the same nodes in the same order and the same errors.
/// Nodes are told apart by their text, which is unique per element.
/// </summary>
public class PredicateCharacterizationTests
{
    private const string Document =
        "<r>"
        + "<i k=\"a\" n=\"1\">p</i>"
        + "<i k=\"b\" n=\"2\">q</i>"
        + "<i n=\"3\">r</i>"
        + "<i k=\"a\" n=\"x\">s</i>"
        + "<i k=\"\">t</i>"
        + "<g><i k=\"a\" n=\"5\">u</i><j k=\"a\">v</j></g>"
        + "<i k=\"a\"><k>a</k>w</i>"
        + "<i k=\"c\"><k>b</k><k>a</k>y</i>"
        + "<m a=\"1\" b=\"2\" c=\"3\">z</m>"
        + "</r>";

    [Test]
    // Attribute against a string literal, every relation.
    [Arguments("/r/i[@k = 'a']", "p|s|aw")]
    [Arguments("/r/i[@k != 'a']", "q|t|bay")]
    [Arguments("/r/i[@k < 'b']", "p|s|t|aw")]
    [Arguments("/r/i[@k <= 'b']", "p|q|s|t|aw")]
    [Arguments("/r/i[@k > 'a']", "q|bay")]
    [Arguments("/r/i[@k >= 'a']", "p|q|s|aw|bay")]
    [Arguments("/r/i[@k = '']", "t")]
    [Arguments("/r/i[@missing = 'a']", "")]
    [Arguments("/r/i[@missing != 'a']", "")]
    [Arguments("/r/i[@* = 'a']", "p|s|aw")]
    [Arguments("/r/i[@* = '2']", "q")]
    [Arguments("/r/i[@* != 'a']", "p|q|r|s|t|bay")]
    // The literal on the left.
    [Arguments("/r/i['a' = @k]", "p|s|aw")]
    [Arguments("/r/i['b' < @k]", "bay")]
    // Child and self operands.
    [Arguments("/r/i[k = 'a']", "aw|bay")]
    [Arguments("/r/i[k != 'a']", "bay")]
    [Arguments("/r/i[. = 'p']", "p")]
    [Arguments("/r/i[. != 'p']", "q|r|s|t|aw|bay")]
    [Arguments("/r/i[text() = 'w']", "aw")]
    [Arguments("/r/i/@k[. = 'a']", "a|a|a")]
    [Arguments("/r/i/@n[. > '1']", "2|3|x")]
    // Combinations stay in the generic form and must not change.
    [Arguments("/r/i[@k = 'a' and @n = '1']", "p")]
    [Arguments("/r/i[@k = 'a' or @k = 'b']", "p|q|s|aw")]
    [Arguments("/r/i[not(@k = 'a')]", "q|r|t|bay")]
    [Arguments("/r/i[@k = 'a'][@n = '1']", "p")]
    [Arguments("/r/i[@k = 'a'][2]", "s")]
    [Arguments("/r/i[@k = 'a'][last()]", "aw")]
    [Arguments("/r/i[@k = 'a'][position() > 1]", "s|aw")]
    [Arguments("/r/i[@k]", "p|q|s|t|aw|bay")]
    [Arguments("/r/i[@k = ('a', 'b')]", "p|q|s|aw")]
    // Descendant and wildcard forms.
    [Arguments("//i[@k = 'a']", "p|s|u|aw")]
    [Arguments("//*[@k = 'a']", "p|s|u|v|aw")]
    [Arguments("/r/*[@k = 'a']", "p|s|aw")]
    [Arguments("/r/g/*[@k = 'a']", "u|v")]
    [Arguments("/r/i[@k = 'a']/@n", "1|x")]
    [Arguments("/r/i[@k = 'a']/k", "a")]
    [Arguments("count(/r/i[@k = 'a'])", "3")]
    [Arguments("count(//i[@k = 'a'])", "4")]
    [Arguments("exists(/r/i[@k = 'zz'])", "false")]
    [Arguments("boolean(/r/i[@k = 'c'])", "true")]
    [Arguments("/r/i[@k = 'a'] = 'p'", "true")]
    [Arguments("string(/r/i[@k = 'b'])", "q")]
    // Numbers: an attribute that is not a number raises FORG0001 for the first such candidate, in document order.
    [Arguments("/r/i[@n = 2]", "error:FORG0001")]
    [Arguments("/r/g/i[@n = 5]", "u")]
    [Arguments("/r/i[@n = 'x']", "s")]
    [Arguments("/r/i[@k = 1]", "error:FORG0001")]
    // Value comparison keeps its own rules: an empty operand gives the empty sequence, and two items are an error.
    [Arguments("/r/i[@k eq 'a']", "p|s|aw")]
    [Arguments("/r/i[k eq 'a']", "error:XPTY0004")]
    [Arguments("/r/i[xs:string(@k) = 'a']", "p|s|aw")]
    public async Task Evaluate_PredicateAgainstALiteral_DeliversTheRecordedNodes(string expression, string expected) =>
        await Assert.That(ApiFixture.Run(expression, Document)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/node()[. = 'c']", "c")]
    [Arguments("/r/node()[. != 'c']", "x")]
    [Arguments("/r/node()[. = 'x']", "x")]
    public async Task Evaluate_ContextItemAgainstALiteral_DecidesCommentsAndElements(
        string expression,
        string expected
    ) => await Assert.That(ApiFixture.Run(expression, "<r><!--c--><e>x</e></r>")).IsEqualTo(expected);

    [Test]
    [Arguments("/r/m[@* = '9']", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/m[@* = '9']", 3, "")]
    [Arguments("/r/m[@* = '2']", 3, "z")]
    [Arguments("/r/m['2' = @*]", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/i[@k = 'a']", 3, "p|s|aw")]
    public async Task Evaluate_PredicateOperand_IsBoundByTheSequenceSizeLimit(
        string expression,
        int size,
        string expected
    )
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(size);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));

        var outcome = compiled.TryEvaluate(context);

        await Assert
            .That(
                outcome.Status == XPathEvaluationStatus.Ok
                    ? ApiFixture.Render(outcome.Value)
                    : $"error:{outcome.Diagnostic.Code}"
            )
            .IsEqualTo(expected);
    }

    [Test]
    public async Task Evaluate_PredicateAgainstALiteral_RaisesTheSequenceSizeErrorLikeTheListPipeline()
    {
        var expression = ApiFixture.Compile("/r/i[@k = 'a']");
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(2);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));

        var outcome = expression.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }

    [Test]
    [Arguments("/r/i[@k = 'a']", 1_000_000, "p|s|aw", 29)]
    [Arguments("//i[@k = 'a']", 1_000_000, "p|s|u|aw", 31)]
    public async Task Evaluate_PredicateAgainstALiteral_ChargesTheRecordedWork(
        string expression,
        long limit,
        string expected,
        long used
    )
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        var budget = new XPathWorkBudget(limit);
        context.WorkBudget = budget;
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(ApiFixture.Render(outcome.Value)).IsEqualTo(expected);
        await Assert.That(budget.Used).IsEqualTo(used);
    }

    [Test]
    public async Task Evaluate_PredicateAgainstALiteral_RaisesTheBudgetErrorWhenTheWorkIsSpent()
    {
        var compiled = ApiFixture.Compile("/r/i[@k = 'a']");
        using var context = new XPathEvaluationContext();
        context.WorkBudget = new XPathWorkBudget(3);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }
}
