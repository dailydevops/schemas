namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Characterization of the results of paths whose last step carries a predicate that compares a node with a numeric literal (#999).
/// The expected values were recorded on the implementation that runs such predicates through the generic comparison node; a faster
/// execution must deliver the same nodes in the same order, the same casts (FORG0001 for a value that is not a number), the same
/// errors, and the same work. Nodes are told apart by their text, which is unique per element.
/// </summary>
public class NumericPredicateCharacterizationTests
{
    // Values that are numbers, one that is not, and a missing one.
    private const string Clean =
        "<r><i q=\"1\">a</i><i q=\"2\">b</i><i q=\"3\">c</i><i>d</i><i q=\"4\"><n>9</n>e</i><i q=\" 7 \"><n>3</n><n>30</n>f</i></r>";

    // Values that are not numbers among numbers.
    private const string Mixed =
        "<r>"
        + "<i q=\"5\" p=\"1.5\">a</i>"
        + "<i q=\"x\" p=\"7\">b</i>"
        + "<i q=\"\" p=\"1e1\">c</i>"
        + "<i q=\"NaN\" p=\"INF\">d</i>"
        + "<i q=\"5.0\"><n>19</n>e</i>"
        + "<g><i q=\"100\">j</i><j q=\"5\">k</j></g>"
        + "<m a=\"1\" b=\"x\">z</m>"
        + "</r>";

    [Test]
    // Every relation, integer literal.
    [Arguments("/r/i[@q = 2]", "b")]
    [Arguments("/r/i[@q != 2]", "a|c|9e|330f")]
    [Arguments("/r/i[@q < 3]", "a|b")]
    [Arguments("/r/i[@q <= 3]", "a|b|c")]
    [Arguments("/r/i[@q > 3]", "9e|330f")]
    [Arguments("/r/i[@q >= 3]", "c|9e|330f")]
    // The literal on the left.
    [Arguments("/r/i[2 = @q]", "b")]
    [Arguments("/r/i[3 < @q]", "9e|330f")]
    [Arguments("/r/i[3 >= @q]", "a|b|c")]
    [Arguments("/r/i[3 > @q]", "a|b")]
    // Decimal and double literals, and a literal that is not an integer.
    [Arguments("/r/i[@q = 2.0]", "b")]
    [Arguments("/r/i[@q > 2.5]", "c|9e|330f")]
    [Arguments("/r/i[@q = 2e0]", "b")]
    [Arguments("/r/i[@q < 0.25e1]", "a|b")]
    [Arguments("/r/i[@q = xs:float(2)]", "b")]
    [Arguments("/r/i[@q = xs:double(2)]", "b")]
    [Arguments("/r/i[@q = number('NaN')]", "")]
    [Arguments("/r/i[@q != number('NaN')]", "a|b|c|9e|330f")]
    [Arguments("/r/i[@q > -1]", "a|b|c|9e|330f")]
    [Arguments("/r/i[@q = -2]", "")]
    // Missing operands, and the other axes and tests.
    [Arguments("/r/i[@missing = 2]", "")]
    [Arguments("/r/i[@missing != 2]", "")]
    [Arguments("/r/i[@* = 2]", "b")]
    [Arguments("/r/i[n = 9]", "9e")]
    [Arguments("/r/i[n > 8]", "9e|330f")]
    [Arguments("/r/i[n = 3]", "330f")]
    [Arguments("/r/i[n < 20]", "9e|330f")]
    [Arguments("/r/i[n = 30]", "330f")]
    [Arguments("/r/i[n != 3]", "9e|330f")]
    [Arguments("/r/i[n = 4]", "")]
    [Arguments("/r/i[text() = 3]", "error:FORG0001")]
    [Arguments("/r/i/@q[. = 2]", "2")]
    [Arguments("/r/i/@q[. > 1]", "2|3|4| 7 ")]
    [Arguments("/r/i/@q[2 < .]", "3|4| 7 ")]
    [Arguments("/r/i/n[. = 9]", "9")]
    [Arguments("/r/i/n[. >= 9]", "9|30")]
    [Arguments("/r/i[@q = 7]", "330f")]
    [Arguments("count(/r/i[@q > 1])", "4")]
    [Arguments("exists(/r/i[@q > 3])", "true")]
    [Arguments("boolean(/r/i[@q > 7])", "false")]
    [Arguments("//i[@q < 3]", "a|b")]
    [Arguments("//n[. = 30]", "30")]
    [Arguments("/r/i[@q > 3]/n", "9|3|30")]
    [Arguments("/r/i[@q = 2] = 'b'", "true")]
    // Combinations and other forms stay in the generic form and must not change.
    [Arguments("/r/i[@q = 2 and @q > 1]", "b")]
    [Arguments("/r/i[@q = 2 or @q = 4]", "b|9e")]
    [Arguments("/r/i[not(@q = 2)]", "a|c|d|9e|330f")]
    [Arguments("/r/i[@q = (2, 4)]", "b|9e")]
    [Arguments("/r/i[@q = 2][1]", "b")]
    [Arguments("/r/i[@q > 1][last()]", "330f")]
    [Arguments("/r/i[@q > 1][2]", "c")]
    [Arguments("/r/i[@q eq 2]", "error:XPTY0004")]
    [Arguments("/r/i[xs:integer(@q) = 2]", "b")]
    [Arguments("/r/i[@q = 1 + 1]", "b")]
    [Arguments("/r/i[@q = @q]", "a|b|c|9e|330f")]
    [Arguments("/r/i[@q = '2']", "b")]
    public async Task Evaluate_PredicateAgainstANumber_DeliversTheRecordedNodes(string expression, string expected) =>
        await Assert.That(ApiFixture.Run(expression, Clean)).IsEqualTo(expected);

    [Test]
    // The first candidate whose value is not a number raises FORG0001, in document order, unless an earlier operand node matched.
    [Arguments("/r/i[@q = 5]", "error:FORG0001")]
    [Arguments("/r/i[@q != 99]", "error:FORG0001")]
    [Arguments("/r/i[5 = @q]", "error:FORG0001")]
    [Arguments("/r/i[@p = 7]", "b")]
    [Arguments("/r/i[@p > 1]", "a|b|c|d")]
    [Arguments("/r/i[@p < 1]", "")]
    [Arguments("/r/i[@* = 5]", "error:FORG0001")]
    [Arguments("/r/i[@* = 5.0]", "error:FORG0001")]
    [Arguments("/r/i[. = 19]", "error:FORG0001")]
    [Arguments("/r/i[n = 19]", "19e")]
    [Arguments("/r/i[n = 'x']", "")]
    [Arguments("/r/i/@q[. = 5]", "error:FORG0001")]
    [Arguments("/r/g/i[@q = 100]", "j")]
    [Arguments("/r/g/*[@q = 5]", "k")]
    [Arguments("/r/g/*[@q != 5]", "j")]
    [Arguments("/r/g/*[@q <= 5]", "k")]
    [Arguments("/r/g/*[@q >= 5]", "j|k")]
    [Arguments("/r/g/*[@q = 5.0]", "k")]
    [Arguments("/r/g/*[@q = 5e0]", "k")]
    [Arguments("/r/g/*[@q = 1e2]", "j")]
    [Arguments("/r/g/*[@q = 100.00]", "j")]
    [Arguments("/r/g/*[5 < @q]", "j")]
    [Arguments("/r/g/*[5 >= @q]", "k")]
    [Arguments("/r/m[@* = 1]", "z")]
    [Arguments("/r/m[1 = @*]", "z")]
    [Arguments("/r/m[@* = 1.0]", "z")]
    [Arguments("/r/m[@* = 2]", "error:FORG0001")]
    [Arguments("/r/m[@* != 1]", "error:FORG0001")]
    [Arguments("/r/m[@* >= 1]", "z")]
    [Arguments("/r/m[@b = 1]", "error:FORG0001")]
    [Arguments("/r/m[@a = 1]", "z")]
    [Arguments("count(/r/i[@q = 5])", "error:FORG0001")]
    [Arguments("exists(/r/i[@q = 5])", "error:FORG0001")]
    [Arguments("/r/i[@q = 5][1]", "error:FORG0001")]
    public async Task Evaluate_PredicateAgainstANumber_RaisesTheRecordedCastError(string expression, string expected) =>
        await Assert.That(ApiFixture.Run(expression, Mixed)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/node()[. = 5]", "error:XPTY0004")]
    [Arguments("/r/node()[. != 5]", "error:XPTY0004")]
    [Arguments("/r/e[. = 5]", "5")]
    [Arguments("/r/e[5 = .]", "5")]
    [Arguments("/r/e/node()[. = 5]", "5")]
    public async Task Evaluate_ContextItemAgainstANumber_DecidesCommentsAndElements(
        string expression,
        string expected
    ) => await Assert.That(ApiFixture.Run(expression, "<r><!--5--><e>5</e></r>")).IsEqualTo(expected);

    [Test]
    [Arguments("/r/m[@* = 9]", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/m[@* = 9]", 3, "")]
    [Arguments("/r/m[@* = 2]", 3, "z")]
    [Arguments("/r/m[2 = @*]", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/m[@z = 2]", 2, "")]
    [Arguments("/r/m[@x = 1]", 2, "")]
    [Arguments("/r/i[@q = 2]", 3, "b")]
    public async Task Evaluate_NumericPredicateOperand_IsBoundByTheSequenceSizeLimit(
        string expression,
        int size,
        string expected
    )
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(size);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(SizeDocument)));

        var outcome = compiled.TryEvaluate(context);

        await Assert
            .That(
                outcome.Status == XPathEvaluationStatus.Ok
                    ? ApiFixture.Render(outcome.Value)
                    : $"error:{outcome.Diagnostic.Code}"
            )
            .IsEqualTo(expected);
    }

    // The operand of the second candidate has more nodes than the limit, and its first node is not a number.
    private const string SizeDocument =
        "<r><i q=\"1\">a</i><i q=\"2\">b</i><i q=\"3\">c</i><m a=\"1\" b=\"2\" c=\"3\">z</m></r>";

    [Test]
    [Arguments("/r/i[@q = 2]", 1_000_000, "b", 25)]
    [Arguments("//i[@q = 2]", 1_000_000, "b", 23)]
    [Arguments("/r/i[2 = @q]", 1_000_000, "b", 26)]
    [Arguments("/r/i[@q > 1]", 1_000_000, "b|c|9e|330f", 25)]
    [Arguments("/r/i[n = 3]", 1_000_000, "330f", 20)]
    [Arguments("/r/i[@q != 2]", 1_000_000, "a|c|9e|330f", 25)]
    [Arguments("/r/i/@q[. > 2]", 1_000_000, "3|4| 7 ", 30)]
    [Arguments("/r/i[. = 2]", 1_000_000, "", 6)]
    public async Task Evaluate_PredicateAgainstANumber_ChargesTheRecordedWork(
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
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Clean)));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(ApiFixture.Render(outcome.Value)).IsEqualTo(expected);
        await Assert.That(budget.Used).IsEqualTo(used);
    }

    [Test]
    public async Task Evaluate_PredicateAgainstANumber_RaisesTheBudgetErrorWhenTheWorkIsSpent()
    {
        var compiled = ApiFixture.Compile("/r/i[@q = 2]");
        using var context = new XPathEvaluationContext();
        context.WorkBudget = new XPathWorkBudget(3);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Clean)));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    public async Task Evaluate_NumericPredicate_RaisesTheSequenceSizeErrorBeforeTheCastError()
    {
        // The operand @* has three nodes and the first is not a number: the list pipeline builds the operand before it compares.
        var compiled = ApiFixture.Compile("/r/m[@* = 2]");
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(2);
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load("<r><m x=\"x\" y=\"1\" w=\"2\">y</m></r>")));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }
}
