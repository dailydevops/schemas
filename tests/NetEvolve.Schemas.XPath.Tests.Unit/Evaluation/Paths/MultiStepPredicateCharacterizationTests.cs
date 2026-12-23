namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Collations;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Characterization of the results of paths whose last step carries a predicate that compares a multi-step relative path with a literal,
/// or tests whether a relative path has a node at all (#999). The expected values were recorded on the implementation that runs such
/// predicates through the focus, the operand sequence, and the generic comparison node; a faster execution must deliver the same nodes in
/// the same order, the same casts, the same errors, and the same work. Nodes are told apart by their string value, which is unique per
/// element.
/// </summary>
public class MultiStepPredicateCharacterizationTests
{
    // Items of lines: several, one, none, a missing item, a second value, an empty value, an attribute, and a text node.
    private const string Lines =
        "<r>"
        + "<l>a<it><t><c>S</c></t><t><c>Z</c></t></it></l>"
        + "<l>b<it><t><c>Z</c></t></it></l>"
        + "<l>c<it/></l>"
        + "<l>d</l>"
        + "<l>e<it><t><c>S</c><c>E</c></t><x/></it></l>"
        + "<l>f<it k=\"S\"><t/></it></l>"
        + "<l>g<it><t><c/></t></it></l>"
        + "<l>h<it><!--S--><t><c>S</c></t></it></l>"
        + "</r>";

    // Numbers, values that are not numbers, in and after a match.
    private const string Numbers =
        "<r>"
        + "<l>a<it><q>5</q></it></l>"
        + "<l>b<it><q>7</q><q>8</q></it></l>"
        + "<l>c<it><q>1</q><q>x</q></it></l>"
        + "<l>d<it><q>x</q><q>7</q></it></l>"
        + "<l>e<it><q>NaN</q></it></l>"
        + "<l>f<it><q>7</q></it></l>"
        + "<l>g</l>"
        + "</r>";

    private const string CleanNumbers =
        "<r><l>a<it><q>5</q></it></l><l>b<it><q>7</q><q>8</q></it></l><l>c<it><q>1</q><q>2.5</q></it></l><l>d<it><q> 7 </q></it></l><l>e<it><q/></it><it><q>9</q></it></l><l>f</l></r>";

    [Test]
    // Every relation, string literal, the literal on either side.
    [Arguments("/r/l[it/t/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c != 'S']", "aSZ|bZ|eSE|g")]
    [Arguments("/r/l[it/t/c < 'T']", "aSZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c <= 'S']", "aSZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c > 'T']", "aSZ|bZ")]
    [Arguments("/r/l[it/t/c >= 'S']", "aSZ|bZ|eSE|hS")]
    [Arguments("/r/l['S' = it/t/c]", "aSZ|eSE|hS")]
    [Arguments("/r/l['T' > it/t/c]", "aSZ|eSE|g|hS")]
    [Arguments("/r/l['T' <= it/t/c]", "aSZ|bZ")]
    [Arguments("/r/l['S' != it/t/c]", "aSZ|bZ|eSE|g")]
    // Two, three, and four steps; the other axes and tests.
    [Arguments("/r/l[it/t = 'S']", "aSZ|hS")]
    [Arguments("/r/l[it/t = '']", "f|g")]
    [Arguments("/r/l[it/t = 'SE']", "eSE")]
    [Arguments("/r/l[it/@k = 'S']", "f")]
    [Arguments("/r/l[it/@k != 'S']", "")]
    [Arguments("/r/l[it/@* = 'S']", "f")]
    [Arguments("/r/l[it/t/c/text() = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c/text() != 'S']", "aSZ|bZ|eSE")]
    [Arguments("/r/l[it/* = 'SE']", "eSE")]
    [Arguments("/r/l[it/node()/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/node() = 'S']", "aSZ|hS")]
    [Arguments("/r/l[it/comment() = 'S']", "hS")]
    [Arguments("/r/l[it/self::it/t/c = 'Z']", "aSZ|bZ")]
    [Arguments("/r/l[it/t/c = '']", "g")]
    [Arguments("/r/l[x/y/z = 'S']", "")]
    [Arguments("/r/l[x/y/z != 'S']", "")]
    [Arguments("/r/l[it/t/missing = 'S']", "")]
    [Arguments("/r/l[it/t/c/@k = 'S']", "")]
    [Arguments("/r/l[it/t/c = 'S'][1]", "aSZ")]
    [Arguments("/r/l[it/t/c = 'S'][last()]", "hS")]
    [Arguments("/r/l[it/t/c = 'S']/it/t", "S|Z|SE|S")]
    [Arguments("//l[it/t/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("//t[c = 'S']", "S|SE|S")]
    [Arguments("//it[t/c = 'E']", "SE")]
    [Arguments("//c[. = 'S']", "S|S|S")]
    [Arguments("count(/r/l[it/t/c = 'S'])", "3")]
    [Arguments("exists(/r/l[it/t/c = 'S'])", "true")]
    [Arguments("boolean(/r/l[it/t/c = 'Q'])", "false")]
    [Arguments("/r/l[it/t/c = 'S'] = 'aSZ'", "true")]
    // Other forms stay in the generic form and must not change.
    [Arguments("/r/l[it/t/c = ('S', 'Z')]", "aSZ|bZ|eSE|hS")]
    [Arguments("/r/l[it/t/c = 'S' and it/t/c = 'Z']", "aSZ")]
    [Arguments("/r/l[it/t/c = 'S' or it/t/c = 'Z']", "aSZ|bZ|eSE|hS")]
    [Arguments("/r/l[not(it/t/c = 'S')]", "bZ|c|d|f|g")]
    [Arguments("/r/l[it/t[1]/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t[2]/c = 'Z']", "aSZ")]
    [Arguments("/r/l[(it/t/c) = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c[. = 'S'] = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c = it/t/c]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c eq 'S']", "error:XPTY0004")]
    [Arguments("/r/l[../l/it/t/c = 'S']", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[it/t/c/.. = 'S']", "aSZ|hS")]
    [Arguments("/r/l[./it/t/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[string(it/t/c) = 'S']", "error:XPTY0004")]
    [Arguments("/r/l[it/t/c = 1]", "error:FORG0001")]
    public async Task Evaluate_PredicateAgainstAMultiStepOperand_DeliversTheRecordedNodes(
        string expression,
        string expected
    ) => await Assert.That(ApiFixture.Run(expression, Lines)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/q = 7]", "error:FORG0001")]
    [Arguments("/r/l[it/q = 8]", "error:FORG0001")]
    [Arguments("/r/l[it/q != 99]", "error:FORG0001")]
    [Arguments("/r/l[7 = it/q]", "error:FORG0001")]
    [Arguments("/r/l[it/q > 1]", "error:FORG0001")]
    [Arguments("/r/l[it/q = 5]", "error:FORG0001")]
    [Arguments("/r/l[it/q = 5][1]", "error:FORG0001")]
    [Arguments("count(/r/l[it/q = 5])", "error:FORG0001")]
    public async Task Evaluate_MultiStepOperandAgainstANumber_RaisesTheRecordedCastError(
        string expression,
        string expected
    ) => await Assert.That(ApiFixture.Run(expression, Numbers)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/q = 7]", "b78|d 7 ")]
    [Arguments("/r/l[it/q = 8]", "b78")]
    [Arguments("/r/l[it/q != 7]", "a5|b78|c12.5|e9")]
    [Arguments("/r/l[it/q < 3]", "c12.5")]
    [Arguments("/r/l[it/q <= 5]", "a5|c12.5")]
    [Arguments("/r/l[it/q > 8]", "e9")]
    [Arguments("/r/l[it/q >= 8]", "b78|e9")]
    [Arguments("/r/l[7 = it/q]", "b78|d 7 ")]
    [Arguments("/r/l[7 < it/q]", "b78|e9")]
    [Arguments("/r/l[it/q = 2.5]", "c12.5")]
    [Arguments("/r/l[it/q = 2.5e0]", "c12.5")]
    [Arguments("/r/l[it/q = 7.0]", "b78|d 7 ")]
    [Arguments("/r/l[it/q = number('NaN')]", "")]
    [Arguments("/r/l[it/q != number('NaN')]", "a5|b78|c12.5|d 7 |e9")]
    [Arguments("/r/l[it/q = 9]", "e9")]
    [Arguments("/r/l[it/q = -1]", "")]
    [Arguments("/r/l[missing/q = 9]", "")]
    public async Task Evaluate_MultiStepOperandAgainstANumber_DeliversTheRecordedNodes(
        string expression,
        string expected
    )
    {
        // The line with an empty value is the one that raises; the others are covered by the document without it.
        var clean = CleanNumbers.Replace("<it><q/></it>", "<it/>", StringComparison.Ordinal);
        await Assert.That(ApiFixture.Run(expression, clean)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("/r/l[it/q = 9]", "error:FORG0001")]
    [Arguments("/r/l[it/q != 99]", "error:FORG0001")]
    public async Task Evaluate_MultiStepOperandAgainstANumber_RaisesFORG0001ForAnEmptyValue(
        string expression,
        string expected
    ) => await Assert.That(ApiFixture.Run(expression, CleanNumbers)).IsEqualTo(expected);

    [Test]
    // Existence of a relative path.
    [Arguments("/r/l[it]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[it/t]", "aSZ|bZ|eSE|f|g|hS")]
    [Arguments("/r/l[it/t/c]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c/text()]", "aSZ|bZ|eSE|hS")]
    [Arguments("/r/l[it/@k]", "f")]
    [Arguments("/r/l[it/@*]", "f")]
    [Arguments("/r/l[it/x]", "eSE")]
    [Arguments("/r/l[it/*]", "aSZ|bZ|eSE|f|g|hS")]
    [Arguments("/r/l[it/node()]", "aSZ|bZ|eSE|f|g|hS")]
    [Arguments("/r/l[it/comment()]", "hS")]
    [Arguments("/r/l[it/text()]", "")]
    [Arguments("/r/l[node()]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[*]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[text()]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[missing]", "")]
    [Arguments("/r/l[it/missing]", "")]
    [Arguments("/r/l[missing/it]", "")]
    [Arguments("/r/l[@id]", "")]
    [Arguments("/r/l[it/t/c/@k]", "")]
    [Arguments("/r/l[it/self::it]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[self::l]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[self::x]", "")]
    [Arguments("/r/l[parent::r]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[descendant::c]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[descendant-or-self::l]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[following-sibling::l]", "aSZ|bZ|c|d|eSE|f|g")]
    [Arguments("/r/l[preceding-sibling::l]", "bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[ancestor::r]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[..]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("//t[c]", "S|Z|Z|SE||S")]
    [Arguments("//t[c/text()]", "S|Z|Z|SE|S")]
    [Arguments("//it[t]", "SZ|Z|SE|||S")]
    [Arguments("//c[text()]", "S|Z|Z|S|E|S")]
    [Arguments("//l[it/t]", "aSZ|bZ|eSE|f|g|hS")]
    [Arguments("/r/l/it[t/c]", "SZ|Z|SE||S")]
    [Arguments("/r/l/it/t[c]", "S|Z|Z|SE||S")]
    [Arguments("/r/l/it/@k[.]", "S")]
    [Arguments("/r/l[it][1]", "aSZ")]
    [Arguments("/r/l[it][last()]", "hS")]
    [Arguments("/r/l[it/t][2]", "bZ")]
    [Arguments("/r/l[not(it)]", "d")]
    [Arguments("/r/l[it and x]", "")]
    [Arguments("/r/l[it/x and it/t]", "eSE")]
    [Arguments("/r/l[it or d]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[it/t[c]]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c[. = 'S']]", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c[2]]", "eSE")]
    [Arguments("/r/l[(it)]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[./it]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[it/.]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[(it | x)]", "aSZ|bZ|c|eSE|f|g|hS")]
    [Arguments("/r/l[/r]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[//c]", "aSZ|bZ|c|d|eSE|f|g|hS")]
    [Arguments("/r/l[it/t/c/text()/..]", "aSZ|bZ|eSE|hS")]
    [Arguments("count(/r/l[it/t])", "6")]
    [Arguments("exists(/r/l[it/@k])", "true")]
    [Arguments("empty(/r/l[it/@z])", "true")]
    [Arguments("/r/l[it] = 'bZ'", "true")]
    public async Task Evaluate_ExistencePredicate_DeliversTheRecordedNodes(string expression, string expected) =>
        await Assert.That(ApiFixture.Run(expression, Lines)).IsEqualTo(expected);

    [Test]
    // The walks of the operand: every intermediate step is bounded by the sequence size limit, and so is the last one.
    [Arguments("/r/l[it/t/c = '2']", 1, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c = '2']", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c = '2']", 3, "L123")]
    [Arguments("/r/l[it/t/c = '9']", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c = '9']", 3, "")]
    [Arguments("/r/l['2' = it/t/c]", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c = 2]", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c = 2]", 3, "L123")]
    [Arguments("/r/l[it/t = '2']", 1, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t = '2']", 2, "")]
    [Arguments("/r/l[it/t/c/text() = '2']", 2, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/c/text() = '2']", 3, "L123")]
    // Existence stops at the first node, so the later nodes of the last step are never counted.
    [Arguments("/r/l[it/t/c]", 1, "L123")]
    [Arguments("/r/l[it/t]", 1, "L123")]
    [Arguments("/r/l[it]", 1, "L123")]
    [Arguments("/r/l[it/*/c]", 1, "L123")]
    [Arguments("/r/l[it/*/missing]", 1, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/*/missing]", 2, "")]
    [Arguments("/r/l[it/t/missing]", 1, "error:{urn:netevolve:schemas:xpath}XP0004")]
    [Arguments("/r/l[it/t/missing]", 2, "")]
    [Arguments("/r/l[x/c]", 1, "")]
    public async Task Evaluate_MultiStepPredicate_IsBoundByTheSequenceSizeLimit(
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

    // One line; its item has two tables, the first with two cells, so three cells in all.
    private const string SizeDocument = "<r><l>L<it><t><c>1</c><c>2</c></t><t><c>3</c></t></it></l></r>";

    [Test]
    public async Task Evaluate_MultiStepPredicate_RaisesTheSequenceSizeErrorBeforeTheCastError()
    {
        // The operand has three cells and the first is not a number: the list pipeline builds the operand before it compares.
        var compiled = ApiFixture.Compile("/r/l[it/t/c = 2]");
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(2);
        context.SetContextItem(
            XdmItem.FromNode(ApiFixture.Load("<r><l><it><t><c>x</c><c>2</c></t><t><c>3</c></t></it></l></r>"))
        );

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }

    [Test]
    [Arguments("/r/l[it/t/c = 'S']", 1_000_000, "aSZ|eSE|hS", 45)]
    [Arguments("/r/l[it/t/c != 'S']", 1_000_000, "aSZ|bZ|eSE|g", 47)]
    [Arguments("/r/l['S' = it/t/c]", 1_000_000, "aSZ|eSE|hS", 50)]
    [Arguments("/r/l[it/t = 'S']", 1_000_000, "aSZ|hS", 39)]
    [Arguments("/r/l[it/@k = 'S']", 1_000_000, "f", 28)]
    [Arguments("/r/l[x/y = 'S']", 1_000_000, "", 19)]
    [Arguments("/r/l[it/t/c/text() = 'S']", 1_000_000, "aSZ|eSE|hS", 50)]
    [Arguments("//l[it/t/c = 'S']", 1_000_000, "aSZ|eSE|hS", 43)]
    [Arguments("//t[c = 'S']", 1_000_000, "S|SE|S", 28)]
    [Arguments("/r/l[it]", 1_000_000, "aSZ|bZ|c|eSE|f|g|hS", 26)]
    [Arguments("/r/l[it/t]", 1_000_000, "aSZ|bZ|eSE|f|g|hS", 32)]
    [Arguments("/r/l[it/t/c]", 1_000_000, "aSZ|bZ|eSE|g|hS", 37)]
    [Arguments("/r/l[it/@k]", 1_000_000, "f", 27)]
    [Arguments("/r/l[missing]", 1_000_000, "", 19)]
    [Arguments("/r/l[descendant::c]", 1_000_000, "aSZ|bZ|eSE|g|hS", 24)]
    [Arguments("//t[c]", 1_000_000, "S|Z|Z|SE||S", 21)]
    public async Task Evaluate_MultiStepPredicate_ChargesTheRecordedWork(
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
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Lines)));

        var outcome = compiled.TryEvaluate(context);

        await Assert.That(ApiFixture.Render(outcome.Value)).IsEqualTo(expected);
        await Assert.That(budget.Used).IsEqualTo(used);
    }

    [Test]
    [Arguments("/r/l[it/t/c = 'S']", 20, "error:{urn:netevolve:schemas:xpath}XP0010;21")]
    [Arguments("/r/l[it/t/c = 'S']", 40, "error:{urn:netevolve:schemas:xpath}XP0010;41")]
    [Arguments("/r/l[it/t/c = 'S']", 60, "aSZ|eSE|hS;45")]
    [Arguments("/r/l[it/t/c = 'S']", 80, "aSZ|eSE|hS;45")]
    [Arguments("/r/l[it/t/c = 'S']", 100, "aSZ|eSE|hS;45")]
    [Arguments("/r/l['S' = it/t/c]", 20, "error:{urn:netevolve:schemas:xpath}XP0010;21")]
    [Arguments("/r/l['S' = it/t/c]", 60, "aSZ|eSE|hS;50")]
    [Arguments("/r/l[it/t/c = 'S']/it", 70, "SZ|SE|S;51")]
    [Arguments("/r/l[it/t/c]", 15, "error:{urn:netevolve:schemas:xpath}XP0010;16")]
    [Arguments("/r/l[it/t/c]", 30, "error:{urn:netevolve:schemas:xpath}XP0010;31")]
    [Arguments("/r/l[it/t/c]", 45, "aSZ|bZ|eSE|g|hS;37")]
    [Arguments("/r/l[it/t/c]", 60, "aSZ|bZ|eSE|g|hS;37")]
    [Arguments("/r/l[it]", 10, "error:{urn:netevolve:schemas:xpath}XP0010;11")]
    [Arguments("/r/l[it]", 20, "error:{urn:netevolve:schemas:xpath}XP0010;21")]
    [Arguments("/r/l[it]", 30, "aSZ|bZ|c|eSE|f|g|hS;26")]
    public async Task Evaluate_MultiStepPredicate_RaisesTheBudgetErrorAtTheRecordedPoint(
        string expression,
        long limit,
        string expected
    )
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        var budget = new XPathWorkBudget(limit);
        context.WorkBudget = budget;
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Lines)));

        var outcome = compiled.TryEvaluate(context);

        var result =
            outcome.Status == XPathEvaluationStatus.Ok
                ? ApiFixture.Render(outcome.Value)
                : $"error:{outcome.Diagnostic.Code}";
        await Assert.That($"{result};{budget.Used}").IsEqualTo(expected);
    }

    [Test]
    [Arguments("/r/l[it/t/c = 'S']", "")]
    [Arguments("/r/l[it/t/c != 'S']", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it/t/c = 'Z']", "aSZ|bZ|eSE|hS")]
    [Arguments("/r/l[it/t/c]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it]", "aSZ|bZ|c|eSE|f|g|hS")]
    public async Task Evaluate_MultiStepPredicate_WithATypedAnnotationSource_DeliversTheRecordedNodes(
        string expression,
        string expected
    )
    {
        // The typed value of a cell "S" is the string "Z", so a comparison sees other values; existence does not read values.
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext { Annotations = new ShiftedAnnotations() };
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Lines)));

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
    [Arguments("/r/l[it/t/c = 'S']", "aSZ|eSE|hS")]
    [Arguments("/r/l[it/t/c != 'S']", "aSZ|bZ|eSE|g")]
    [Arguments("/r/l[it/t/c = 1]", "error:FORG0001")]
    [Arguments("/r/l[it/t/c]", "aSZ|bZ|eSE|g|hS")]
    [Arguments("/r/l[it]", "aSZ|bZ|c|eSE|f|g|hS")]
    public async Task Evaluate_MultiStepPredicate_WithADefaultCollation_DeliversTheRecordedNodes(
        string expression,
        string expected
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithCollation(new HostCollations.CaseBlind())
            .WithDefaultCollation(HostCollations.CaseBlindUri)
            .Build();

        await Assert.That(ApiFixture.Run(expression, Lines, statics)).IsEqualTo(expected);
    }

    // The typed value of an element whose text is "S" is the string "Z"; every other node is untyped.
    private sealed class ShiftedAnnotations : IXdmTypeAnnotationSource
    {
        public XdmTypeId GetTypeAnnotation(in XPathNode node) => node.TypeAnnotation;

        public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
        {
            typedValue = default;
            if (node.Kind == XdmNodeKind.Element && node.StringValue() == "S")
            {
                typedValue = XdmItem.FromString("Z");
                return true;
            }

            return false;
        }

        public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
        {
            values = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }
}
