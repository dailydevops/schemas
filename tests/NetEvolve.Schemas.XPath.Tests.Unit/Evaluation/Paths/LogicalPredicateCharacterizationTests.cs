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
/// Characterization of the results of paths whose last step carries a predicate that combines comparisons with a literal and tests of
/// whether a relative path has a node by <see langword="and"/>, <see langword="or"/>, and <see langword="not"/> (#999). The expected values were recorded on the
/// implementation that runs such predicates through the focus, the result sequences, and the generic nodes; a faster execution must deliver
/// the same nodes in the same order, the same casts, the same errors, and the same work. Nodes are told apart by their string value, which is
/// unique per element; an outcome is the rendered result, then a semicolon and the work charged.
/// </summary>
public class LogicalPredicateCharacterizationTests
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

    // A comment, an element, a text node, and a processing instruction as the candidates of one step, and two attributes.
    private const string Kinds = "<r><l>L<it k=\"V\" j=\"U\"><!--X--><t>W</t>Z<?p Y?></it></l></r>";

    // Values that are not numbers, reached by the first line and by none.
    private const string BadAll = "<r><l>a<it><q>x</q></it></l><l>b<it><q>7</q></it></l><l>c</l></r>";
    private const string BadHidden = "<r><l>c</l><l>d<it><z/></it></l></r>";

    // One line; its item has two tables, the first with two cells, so three cells in all.
    private const string SizeDocument = "<r><l>L<it><t><c>1</c><c>2</c></t><t><c>3</c></t></it></l></r>";

    private static string Observe(
        string expression,
        string xml,
        long limit,
        XPathStaticContext? statics = null,
        IXdmTypeAnnotationSource? annotations = null
    )
    {
        var compiled = ApiFixture.Compile(expression, statics);
        using var context = new XPathEvaluationContext();
        if (annotations is not null)
        {
            context.Annotations = annotations;
        }

        var budget = new XPathWorkBudget(limit);
        context.WorkBudget = budget;
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(xml)));

        var outcome = compiled.TryEvaluate(context);

        var result =
            outcome.Status == XPathEvaluationStatus.Ok
                ? ApiFixture.Render(outcome.Value)
                : $"error:{outcome.Diagnostic.Code}";
        return $"{result};{budget.Used}";
    }

    private static string ObserveSize(string expression, int size)
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(size);
        var budget = new XPathWorkBudget(1_000_000);
        context.WorkBudget = budget;
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(SizeDocument)));

        var outcome = compiled.TryEvaluate(context);

        var result =
            outcome.Status == XPathEvaluationStatus.Ok
                ? ApiFixture.Render(outcome.Value)
                : $"error:{outcome.Diagnostic.Code}";
        return $"{result};{budget.Used}";
    }

    private static XPathStaticContext CaseBlindStatics() =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithCollation(new HostCollations.CaseBlind())
            .WithDefaultCollation(HostCollations.CaseBlindUri)
            .Build();

    // A host function that shadows fn:not: it returns the integer one, which as a predicate selects the first position.
    private static XPathStaticContext HostNotStatics() =>
        ApiFixture
            .Builder()
            .WithFunction(new ConstantFunction(new XPathQName(ApiFixture.FunctionNamespace, "not"), 1, 1, 1))
            .Build();

    [Test]
    [Arguments("/r/l[it/t/c = 'S' and it/t/c = 'Z']", "aSZ;62")]
    [Arguments("/r/l[it/t/c = 'S' or it/t/c = 'Z']", "aSZ|bZ|eSE|hS;56")]
    [Arguments("/r/l[it/@k = 'S' or it/t/c = 'S']", "aSZ|eSE|f|hS;52")]
    [Arguments("/r/l[it and it/t/c = 'S']", "aSZ|eSE|hS;52")]
    [Arguments("/r/l[it/t/c = 'S' and it]", "aSZ|eSE|hS;48")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", "aSZ|hS;52")]
    [Arguments("/r/l[not(it/x) and it/t/c = 'S']", "aSZ|hS;56")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x) or it/@k]", "aSZ|f|hS;58")]
    [Arguments("/r/l[(it/t/c = 'S' or it/@k) and it/t]", "aSZ|eSE|f|hS;58")]
    [Arguments("/r/l[it/t/c != 'S' and it/t/c != 'Z']", "aSZ|eSE|g;66")]
    [Arguments("/r/l['S' = it/t/c and it/t = 'S']", "aSZ|hS;60")]
    [Arguments("/r/l[it/t/c = 'S' or 'Z' = it/t/c]", "aSZ|bZ|eSE|hS;59")]
    [Arguments("/r/l[. = 'aSZ' or . = 'g']", "aSZ|g;34")]
    [Arguments("/r/l[. = 'aSZ' and it]", "aSZ;28")]
    [Arguments("/r/l[@id = 'x' or it]", "aSZ|bZ|c|eSE|f|g|hS;26")]
    [Arguments("/r/l[it and it/t and it/t/c]", "aSZ|bZ|eSE|g|hS;56")]
    [Arguments("/r/l[it or x or missing]", "aSZ|bZ|c|eSE|f|g|hS;26")]
    [Arguments("/r/l[x or missing or it/t/c = 'E']", "eSE;47")]
    [Arguments("/r/l[it/t/c = 'S' and it/t/c = 'S' and it/t/c = 'S']", "aSZ|eSE|hS;75")]
    [Arguments("/r/l[not(it)]", "d;34")]
    [Arguments("/r/l[not(it/t/c = 'S')]", "bZ|c|d|f|g;53")]
    [Arguments("/r/l[not('S' = it/t/c)]", "bZ|c|d|f|g;58")]
    [Arguments("/r/l[not(it/missing)]", "aSZ|bZ|c|d|eSE|f|g|hS;34")]
    [Arguments("/r/l[not(it/t/c)]", "c|d|f;45")]
    [Arguments("/r/l[not(it/@k)]", "aSZ|bZ|c|d|eSE|g|hS;35")]
    [Arguments("/r/l[not(it/t/c/text())]", "c|d|f|g;49")]
    [Arguments("/r/l[not(not(it))]", "aSZ|bZ|c|eSE|f|g|hS;42")]
    [Arguments("/r/l[not(not(it/t/c = 'S'))]", "aSZ|eSE|hS;61")]
    [Arguments("/r/l[not(it and x)]", "aSZ|bZ|c|d|eSE|f|g|hS;34")]
    [Arguments("/r/l[not(it/x or it/@k)]", "aSZ|bZ|c|d|g|hS;42")]
    [Arguments("/r/l[not(it/t/c = 'S' and not(it/x))]", "bZ|c|d|eSE|f|g;60")]
    [Arguments("/r/l[not(. = 'aSZ')]", "bZ|c|d|eSE|f|g|hS;35")]
    [Arguments("/r/l[not(. = 'aSZ' or . = 'g')]", "bZ|c|d|eSE|f|hS;42")]
    [Arguments("//l[it/t/c = 'S' and not(it/x)]", "aSZ|hS;50")]
    [Arguments("//t[c = 'S' or not(c)]", "S|SE||S;35")]
    [Arguments("//t[not(c) and not(@id)]", ";29")]
    [Arguments("/r/l/it[t/c and not(@k)]", "SZ|Z|SE||S;49")]
    [Arguments("//c[. = 'S' or . = 'E']", "S|S|E|S;26")]
    [Arguments("//c[not(. = 'S') and not(. = 'Z')]", "E|;37")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)][1]", "aSZ;54")]
    [Arguments("/r/l[not(it)][last()]", "d;35")]
    [Arguments("/r/l[it and not(it/x)]/it/t", "S|Z|Z|||S;65")]
    [Arguments("count(/r/l[it/t/c = 'S' or not(it)])", "4;55")]
    [Arguments("exists(/r/l[it/t/c = 'Q' and it])", "false;48")]
    [Arguments("/r/l[not(it)] = 'd'", "true;35")]
    [Arguments("/r/l[(it)]", "aSZ|bZ|c|eSE|f|g|hS;26")]
    [Arguments("/r/l[(it) and (not(x))]", "aSZ|bZ|c|eSE|f|g|hS;33")]
    [Arguments("/r/l[not((it))]", "d;34")]
    [Arguments("/r/l[not(preceding-sibling::l)]", "aSZ;63")]
    [Arguments("/r/l[not(following-sibling::l)]", "hS;34")]
    [Arguments("/r/l[not(ancestor::q)]", "aSZ|bZ|c|d|eSE|f|g|hS;35")]
    [Arguments("/r/l[not(ancestor::r)]", ";43")]
    [Arguments("/r/l[not(descendant::c)]", "c|d|f;32")]
    [Arguments("/r/l[not(descendant-or-self::c)]", "c|d|f;32")]
    [Arguments("/r/l[not(parent::r)]", ";35")]
    [Arguments("/r/l[not(..)]", ";35")]
    [Arguments("/r/l[not(self::l)]", ";35")]
    [Arguments("/r/l[not(preceding-sibling::l) or not(following-sibling::l)]", "aSZ|hS;76")]
    [Arguments("/r/l[preceding-sibling::l and following-sibling::l]", "bZ|c|d|eSE|f|g;32")]
    [Arguments("/r/l[not(it/t/c/../..)]", "c|d|f;96")]
    [Arguments("/r/l[not(it/..)]", "d;56")]
    [Arguments("/r/l[not(//c)]", ";35")]
    [Arguments("/r/l[not(/r)]", ";35")]
    [Arguments("/r/l[not(it/t | x)]", "c|d;41")]
    [Arguments("/r/l[not(it/t[c])]", "c|d|f;69")]
    [Arguments("/r/l[not(it/t[1])]", "c|d;55")]
    [Arguments("/r/l[not(it/t/c[. = 'S'])]", "bZ|c|d|f|g;84")]
    [Arguments("/r/l[not(./it)]", "d;42")]
    [Arguments("/r/l[not(it/t/c/text()/..)]", "c|d|f|g;95")]
    [Arguments("/r/l[it and not(@a) and not(x) and (it/t or it/@k)]", "aSZ|bZ|eSE|f|g|hS;54")]
    [Arguments("/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]", "aSZ|f|hS;61")]
    [Arguments("/r/l[it/t/c = 'S' and (it/t/c = 'Z' or it/t/c = 'E')]", "aSZ|eSE;72")]
    [Arguments("/r/l[it/t/c = 'Z' or (it/t/c = 'E' and not(it/@k))]", "aSZ|bZ|eSE;66")]
    [Arguments("/r/l[not(it/t/c = 'Z') and it/t/c = 'S']", "eSE|hS;71")]
    [Arguments("/r/l[it/t[c] and it]", "aSZ|bZ|eSE|g|hS;48")]
    [Arguments("/r/l[it/t[1]/c = 'S' and it]", "aSZ|eSE|hS;67")]
    [Arguments("/r/l[it and it/t/c = 'S'][1]", "aSZ;55")]
    [Arguments("/r/l[it/t/c = 'S' and it][2]", "eSE;51")]
    [Arguments("/r/l[it][not(x)]", "aSZ|bZ|c|eSE|f|g|hS;40")]
    [Arguments("/r/l[it/t/c = 'S' and position() = 1]", "aSZ;48")]
    [Arguments("/r/l[position() = 1 or not(it)]", "aSZ|d;40")]
    [Arguments("/r/l[it/t/c = it/t/c and it]", "aSZ|bZ|eSE|g|hS;73")]
    [Arguments("/r/l[it/t/c = 'S' and it/t/c = it/t/c]", "aSZ|eSE|hS;74")]
    [Arguments("/r/l[fn:not(it) and it]", ";34")]
    [Arguments("/r/l[fn:not(it)]", "d;34")]
    [Arguments("/r/l[fn:not(it/t/c = 'S') or x]", "bZ|c|d|f|g;53")]
    [Arguments("/r/l[boolean(it) and not(x)]", "aSZ|bZ|c|eSE|f|g|hS;41")]
    [Arguments("/r/l[exists(it) and it/t/c = 'S']", "aSZ|eSE|hS;60")]
    [Arguments("/r/l[empty(it/x) or it/t/c = 'Z']", "aSZ|bZ|c|d|f|g|hS;41")]
    [Arguments("/r/l[not(it/t/c) and not(it/@k) and not(x)]", "c|d;53")]
    [Arguments("/r/l[not(it) and not(it/t) and not(it/t/c)]", "d;36")]
    [Arguments("/r/l[it and it/t and it/t/c and it/t/c/text() and not(@z) and not(x)]", "aSZ|bZ|eSE|hS;83")]
    [Arguments("/r/l[it = 'S' or not(it/t)]", "c|d|hS;51")]
    [Arguments("/r/l[(it or x) and (it/t or y)]", "aSZ|bZ|eSE|f|g|hS;39")]
    [Arguments("/r/l[it/t/c = 'S' or it/t/c = 'E' or it/t/c = 'Z' or not(it)]", "aSZ|bZ|d|eSE|hS;74")]
    [Arguments("/r/l[1 and it]", "aSZ|bZ|c|eSE|f|g|hS;26")]
    [Arguments("/r/l[it and 'x']", "aSZ|bZ|c|eSE|f|g|hS;26")]
    [Arguments("/r/l[it/t/c = 'S' and true()]", "aSZ|eSE|hS;45")]
    [Arguments("/r/l[false() or it/t/c = 'S']", "aSZ|eSE|hS;45")]
    [Arguments("/r/l[it and it/t/c = 'S' or x]", "aSZ|eSE|hS;52")]
    [Arguments("/r/l[it/t/c eq 'S' and it]", "error:XPTY0004;10")]
    [Arguments("/r/l[string(it/t/c) = 'S' and it]", "error:XPTY0004;11")]
    [Arguments("/r/l[it/t/c = ('S', 'Z') or x]", "aSZ|bZ|eSE|hS;50")]
    [Arguments("/r/l[it/t/c = 1 and it]", "error:FORG0001;11")]
    [Arguments(
        "/r/l[it and it and it and it and it and it and it and it and it and it and it and it and not(x) and not(x) and not(x) and not(x) and not(x) and not(x) and not(x) and not(x)]",
        "aSZ|bZ|c|eSE|f|g|hS;159"
    )]
    [Arguments(
        "/r/l[it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or it/t/c/text() or not(@z) or not(@z) or not(@z) or not(@z) or not(@z) or not(@z)]",
        "aSZ|bZ|c|d|eSE|f|g|hS;99"
    )]
    [Arguments(
        "/r/l[it/t/c/text() and it/t/c/text() and it/t/c/text() and it/t/c/text() and it/t/c/text() and it/t/c/text()]",
        "aSZ|bZ|eSE|hS;121"
    )]
    public async Task Evaluate_LogicalPredicateOverLines_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, Lines, 1_000_000)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l/it/node()[self::node() and . = 'X']", "X;23")]
    [Arguments("/r/l/it/node()[. = 'X' and self::node()]", "X;20")]
    [Arguments("/r/l/it/node()[. = 'X' or self::t]", "X|W;20")]
    [Arguments("/r/l/it/node()[self::t or . = 'Y']", "W|Y;19")]
    [Arguments("/r/l/it/node()[not(. = 'X')]", "W|Z|Y;23")]
    [Arguments("/r/l/it/node()[not(self::t) and . = 'Z']", "Z;23")]
    [Arguments("/r/l/it/node()[. = 'W' and not(self::comment())]", "W;20")]
    [Arguments("/r/l/it/node()[not(self::t) and not(self::comment())]", "Z|Y;24")]
    [Arguments("/r/l/it/node()[self::t and . = 'W']", "W;17")]
    [Arguments("/r/l/it/node()[. != 'X' or self::t]", "W|Z|Y;19")]
    [Arguments("/r/l/it/node()[self::text() and . = 'Z']", "Z;17")]
    [Arguments("/r/l/it/node()[. = 'Y' or . = 'Z']", "Z|Y;22")]
    [Arguments("/r/l/it/node()[. = 'W' or .]", "X|W|Z|Y;19")]
    [Arguments("/r/l/it/@*[. = 'V' or . = 'U']", "V|U;14")]
    [Arguments("/r/l/it/@*[. = 'V' and not(self::node() = 'U')]", "V;16")]
    [Arguments("/r/l/it/node()[* and . = 'W']", ";15")]
    [Arguments("/r/l/it/node()[t = 'W' or text() = 'Z']", ";17")]
    [Arguments("/r/l/it/node()[not(t) and text()]", "W;20")]
    [Arguments("/r/l[it/node() = 'X' and it/t = 'W']", "LWZ;14")]
    [Arguments("/r/l[it/@k = 'V' and not(it/t = 'Q')]", "LWZ;12")]
    public async Task Evaluate_LogicalPredicateOverMixedKinds_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, Kinds, 1_000_000)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/q = 7 and not(it)]", "error:FORG0001;8")]
    [Arguments("/r/l[not(it) and it/q = 7]", ";14")]
    [Arguments("/r/l[it/z and it/q = 7]", ";11")]
    [Arguments("/r/l[not(it/z) and it/q = 7]", "error:FORG0001;10")]
    [Arguments("/r/l[it/q = 7 or it]", "error:FORG0001;8")]
    [Arguments("/r/l[it or it/q = 7]", "ax|b7;11")]
    [Arguments("/r/l[not(it) or it/q = 7]", "error:FORG0001;10")]
    [Arguments("/r/l[it/q != 7 or it]", "error:FORG0001;8")]
    [Arguments("/r/l[it/z or it/q = 7]", "error:FORG0001;9")]
    [Arguments("/r/l[not(it/q = 7)]", "error:FORG0001;9")]
    [Arguments("/r/l[not(it/q = 7 and it)]", "error:FORG0001;9")]
    [Arguments("/r/l[not(it/z and it/q = 7)]", "ax|b7|c;14")]
    [Arguments("/r/l[not(not(it/q = 7))]", "error:FORG0001;10")]
    [Arguments("/r/l[it/q = 7 and it/q = 'x']", "error:FORG0001;8")]
    [Arguments("/r/l[it/q = 'x' and it/q = 7]", "error:FORG0001;11")]
    [Arguments("/r/l[it/q = 'x' or it/q = 7]", "ax|b7;18")]
    [Arguments("/r/l[it/q = 7 or it/q = 'x']", "error:FORG0001;8")]
    [Arguments("/r/l[. = 7 and it]", "error:FORG0001;6")]
    [Arguments("/r/l[it and . = 7]", "error:FORG0001;7")]
    [Arguments("/r/l[not(. = 7)]", "error:FORG0001;7")]
    [Arguments("/r/l[it/q = 7 and it/q]", "error:FORG0001;8")]
    [Arguments("/r/l[it/q and it/q = 7]", "error:FORG0001;10")]
    [Arguments("/r/l[it/q > 1 or it/q < 5]", "error:FORG0001;8")]
    [Arguments("/r/l[it/q = 1 or it/q = 2]", "error:FORG0001;8")]
    [Arguments("/r/l[it/q = 'x']", "ax;15")]
    public async Task Evaluate_LogicalPredicateAgainstValuesThatAreNotNumbers_RaisesTheRecordedErrors(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, BadAll, 1_000_000)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/q = 7 and not(it)]", ";8")]
    [Arguments("/r/l[not(it) and it/q = 7]", ";10")]
    [Arguments("/r/l[it/z and it/q = 7]", ";10")]
    [Arguments("/r/l[not(it/z) and it/q = 7]", ";11")]
    [Arguments("/r/l[it/q = 7 or it]", "d;9")]
    [Arguments("/r/l[it or it/q = 7]", "d;8")]
    [Arguments("/r/l[not(it) or it/q = 7]", "c;11")]
    [Arguments("/r/l[it/q != 7 or it]", "d;9")]
    [Arguments("/r/l[it/z or it/q = 7]", "d;9")]
    [Arguments("/r/l[not(it/q = 7)]", "c|d;10")]
    [Arguments("/r/l[not(it/q = 7 and it)]", "c|d;10")]
    [Arguments("/r/l[not(it/z and it/q = 7)]", "c|d;12")]
    [Arguments("/r/l[not(not(it/q = 7))]", ";12")]
    [Arguments("/r/l[it/q = 7 and it/q = 'x']", ";8")]
    [Arguments("/r/l[it/q = 'x' and it/q = 7]", ";8")]
    [Arguments("/r/l[it/q = 'x' or it/q = 7]", ";9")]
    [Arguments("/r/l[it/q = 7 or it/q = 'x']", ";9")]
    [Arguments("/r/l[. = 7 and it]", "error:FORG0001;6")]
    [Arguments("/r/l[it and . = 7]", "error:FORG0001;9")]
    [Arguments("/r/l[not(. = 7)]", "error:FORG0001;7")]
    [Arguments("/r/l[it/q = 7 and it/q]", ";8")]
    [Arguments("/r/l[it/q and it/q = 7]", ";8")]
    [Arguments("/r/l[it/q > 1 or it/q < 5]", ";9")]
    [Arguments("/r/l[it/q = 1 or it/q = 2]", ";9")]
    [Arguments("/r/l[it/q = 'x']", ";8")]
    public async Task Evaluate_LogicalPredicateWhereAnOperandIsNotReached_DeliversTheRecordedNodes(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, BadHidden, 1_000_000)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/t/c = '2' and it]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;9")]
    [Arguments("/r/l[it/t/c = '2' and it]", 2, "error:{urn:netevolve:schemas:xpath}XP0004;11")]
    [Arguments("/r/l[it/t/c = '2' and it]", 3, "L123;14")]
    [Arguments("/r/l[it/t/c = '2' and it]", 4, "L123;14")]
    [Arguments("/r/l[it and it/t/c = '2']", 1, "error:{urn:netevolve:schemas:xpath}XP0004;10")]
    [Arguments("/r/l[it and it/t/c = '2']", 2, "error:{urn:netevolve:schemas:xpath}XP0004;12")]
    [Arguments("/r/l[it and it/t/c = '2']", 3, "L123;14")]
    [Arguments("/r/l[it and it/t/c = '2']", 4, "L123;14")]
    [Arguments("/r/l[it/t/c = '9' or it/t/c = '9']", 1, "error:{urn:netevolve:schemas:xpath}XP0004;9")]
    [Arguments("/r/l[it/t/c = '9' or it/t/c = '9']", 2, "error:{urn:netevolve:schemas:xpath}XP0004;11")]
    [Arguments("/r/l[it/t/c = '9' or it/t/c = '9']", 3, ";23")]
    [Arguments("/r/l[it/t/c = '9' or it/t/c = '9']", 4, ";23")]
    [Arguments("/r/l[it/t/c = '2' or it]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;9")]
    [Arguments("/r/l[it/t/c = '2' or it]", 2, "error:{urn:netevolve:schemas:xpath}XP0004;11")]
    [Arguments("/r/l[it/t/c = '2' or it]", 3, "L123;13")]
    [Arguments("/r/l[it/t/c = '2' or it]", 4, "L123;13")]
    [Arguments("/r/l[it or it/t/c = '2']", 1, "L123;6")]
    [Arguments("/r/l[it or it/t/c = '2']", 2, "L123;6")]
    [Arguments("/r/l[it or it/t/c = '2']", 3, "L123;6")]
    [Arguments("/r/l[it or it/t/c = '2']", 4, "L123;6")]
    [Arguments("/r/l[not(it/t/c = '2')]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;10")]
    [Arguments("/r/l[not(it/t/c = '2')]", 2, "error:{urn:netevolve:schemas:xpath}XP0004;12")]
    [Arguments("/r/l[not(it/t/c = '2')]", 3, ";14")]
    [Arguments("/r/l[not(it/t/c = '2')]", 4, ";14")]
    [Arguments("/r/l[not(it/t/c = '9')]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;10")]
    [Arguments("/r/l[not(it/t/c = '9')]", 2, "error:{urn:netevolve:schemas:xpath}XP0004;12")]
    [Arguments("/r/l[not(it/t/c = '9')]", 3, "L123;15")]
    [Arguments("/r/l[not(it/t/c = '9')]", 4, "L123;15")]
    [Arguments("/r/l[not(it/*/c)]", 1, ";9")]
    [Arguments("/r/l[not(it/*/c)]", 2, ";9")]
    [Arguments("/r/l[not(it/*/c)]", 3, ";9")]
    [Arguments("/r/l[not(it/*/c)]", 4, ";9")]
    [Arguments("/r/l[not(it/t/c)]", 1, ";9")]
    [Arguments("/r/l[not(it/t/c)]", 2, ";9")]
    [Arguments("/r/l[not(it/t/c)]", 3, ";9")]
    [Arguments("/r/l[not(it/t/c)]", 4, ";9")]
    [Arguments("/r/l[not(it/t)]", 1, ";8")]
    [Arguments("/r/l[not(it/t)]", 2, ";8")]
    [Arguments("/r/l[not(it/t)]", 3, ";8")]
    [Arguments("/r/l[not(it/t)]", 4, ";8")]
    [Arguments("/r/l[not(it)]", 1, ";7")]
    [Arguments("/r/l[not(it)]", 2, ";7")]
    [Arguments("/r/l[not(it)]", 3, ";7")]
    [Arguments("/r/l[not(it)]", 4, ";7")]
    [Arguments("/r/l[not(it/*/missing)]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;9")]
    [Arguments("/r/l[not(it/*/missing)]", 2, "L123;9")]
    [Arguments("/r/l[not(it/*/missing)]", 3, "L123;9")]
    [Arguments("/r/l[not(it/*/missing)]", 4, "L123;9")]
    [Arguments("/r/l[not(it/t/missing)]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;9")]
    [Arguments("/r/l[not(it/t/missing)]", 2, "L123;9")]
    [Arguments("/r/l[not(it/t/missing)]", 3, "L123;9")]
    [Arguments("/r/l[not(it/t/missing)]", 4, "L123;9")]
    [Arguments("/r/l[not(x/c)]", 1, "L123;6")]
    [Arguments("/r/l[not(x/c)]", 2, "L123;6")]
    [Arguments("/r/l[not(x/c)]", 3, "L123;6")]
    [Arguments("/r/l[not(x/c)]", 4, "L123;6")]
    [Arguments("/r/l[not(it/t/c) and it]", 1, ";9")]
    [Arguments("/r/l[not(it/t/c) and it]", 2, ";9")]
    [Arguments("/r/l[not(it/t/c) and it]", 3, ";9")]
    [Arguments("/r/l[not(it/t/c) and it]", 4, ";9")]
    [Arguments("/r/l[it and not(it/*/missing)]", 1, "error:{urn:netevolve:schemas:xpath}XP0004;10")]
    [Arguments("/r/l[it and not(it/*/missing)]", 2, "L123;10")]
    [Arguments("/r/l[it and not(it/*/missing)]", 3, "L123;10")]
    [Arguments("/r/l[it and not(it/*/missing)]", 4, "L123;10")]
    [Arguments("/r/l[it/t/c and it/t/c = '9']", 1, "error:{urn:netevolve:schemas:xpath}XP0004;12")]
    [Arguments("/r/l[it/t/c and it/t/c = '9']", 2, "error:{urn:netevolve:schemas:xpath}XP0004;14")]
    [Arguments("/r/l[it/t/c and it/t/c = '9']", 3, ";17")]
    [Arguments("/r/l[it/t/c and it/t/c = '9']", 4, ";17")]
    [Arguments("/r/l[it/*/c and it/t/c/text()]", 1, "L123;12")]
    [Arguments("/r/l[it/*/c and it/t/c/text()]", 2, "L123;12")]
    [Arguments("/r/l[it/*/c and it/t/c/text()]", 3, "L123;12")]
    [Arguments("/r/l[it/*/c and it/t/c/text()]", 4, "L123;12")]
    [Arguments("/r/l[it/t = '2' or it/t/c = '2']", 1, "error:{urn:netevolve:schemas:xpath}XP0004;8")]
    [Arguments("/r/l[it/t = '2' or it/t/c = '2']", 2, "error:{urn:netevolve:schemas:xpath}XP0004;16")]
    [Arguments("/r/l[it/t = '2' or it/t/c = '2']", 3, "L123;18")]
    [Arguments("/r/l[it/t = '2' or it/t/c = '2']", 4, "L123;18")]
    [Arguments("/r/l[not(it/t/c/text())]", 1, ";10")]
    [Arguments("/r/l[not(it/t/c/text())]", 2, ";10")]
    [Arguments("/r/l[not(it/t/c/text())]", 3, ";10")]
    [Arguments("/r/l[not(it/t/c/text())]", 4, ";10")]
    public async Task Evaluate_LogicalPredicate_IsBoundByTheSequenceSizeLimit(
        string expression,
        int size,
        string expected
    ) => await Assert.That(ObserveSize(expression, size)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 50, "error:{urn:netevolve:schemas:xpath}XP0010;51")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 70, "aSZ|hS;52")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", 100, "aSZ|hS;52")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 50, "aSZ|eSE|f|hS;50")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 70, "aSZ|eSE|f|hS;50")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", 100, "aSZ|eSE|f|hS;50")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 50, "error:{urn:netevolve:schemas:xpath}XP0010;51")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 70, "bZ|c|d|f|g;53")]
    [Arguments("/r/l[not(it/t/c = 'S')]", 100, "bZ|c|d|f|g;53")]
    [Arguments("/r/l[not(it/t/c)]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[not(it/t/c)]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[not(it/t/c)]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[not(it/t/c)]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[not(it/t/c)]", 50, "c|d|f;45")]
    [Arguments("/r/l[not(it/t/c)]", 70, "c|d|f;45")]
    [Arguments("/r/l[not(it/t/c)]", 100, "c|d|f;45")]
    [Arguments("/r/l[it and it/t and it/t/c]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[it and it/t and it/t/c]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[it and it/t and it/t/c]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[it and it/t and it/t/c]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[it and it/t and it/t/c]", 50, "error:{urn:netevolve:schemas:xpath}XP0010;51")]
    [Arguments("/r/l[it and it/t and it/t/c]", 70, "aSZ|bZ|eSE|g|hS;56")]
    [Arguments("/r/l[it and it/t and it/t/c]", 100, "aSZ|bZ|eSE|g|hS;56")]
    [Arguments("/r/l[not(not(it))]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[not(not(it))]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("/r/l[not(not(it))]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[not(not(it))]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;37")]
    [Arguments("/r/l[not(not(it))]", 50, "aSZ|bZ|c|eSE|f|g|hS;42")]
    [Arguments("/r/l[not(not(it))]", 70, "aSZ|bZ|c|eSE|f|g|hS;42")]
    [Arguments("/r/l[not(not(it))]", 100, "aSZ|bZ|c|eSE|f|g|hS;42")]
    [Arguments(
        "/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]",
        8,
        "error:{urn:netevolve:schemas:xpath}XP0010;9"
    )]
    [Arguments(
        "/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]",
        16,
        "error:{urn:netevolve:schemas:xpath}XP0010;17"
    )]
    [Arguments(
        "/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]",
        24,
        "error:{urn:netevolve:schemas:xpath}XP0010;25"
    )]
    [Arguments(
        "/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]",
        36,
        "error:{urn:netevolve:schemas:xpath}XP0010;37"
    )]
    [Arguments(
        "/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]",
        50,
        "error:{urn:netevolve:schemas:xpath}XP0010;51"
    )]
    [Arguments("/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]", 70, "aSZ|f|hS;61")]
    [Arguments("/r/l[(it/t/c = 'S' and not(it/x)) or (it/@k and not(it/t/c))]", 100, "aSZ|f|hS;61")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;18")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 36, "error:{urn:netevolve:schemas:xpath}XP0010;42")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 50, "error:{urn:netevolve:schemas:xpath}XP0010;52")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 70, "aSZ;63")]
    [Arguments("/r/l[not(preceding-sibling::l)]", 100, "aSZ;63")]
    [Arguments("//t[c = 'S' or not(c)]", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("//t[c = 'S' or not(c)]", 16, "error:{urn:netevolve:schemas:xpath}XP0010;17")]
    [Arguments("//t[c = 'S' or not(c)]", 24, "error:{urn:netevolve:schemas:xpath}XP0010;25")]
    [Arguments("//t[c = 'S' or not(c)]", 36, "S|SE||S;35")]
    [Arguments("//t[c = 'S' or not(c)]", 50, "S|SE||S;35")]
    [Arguments("//t[c = 'S' or not(c)]", 70, "S|SE||S;35")]
    [Arguments("//t[c = 'S' or not(c)]", 100, "S|SE||S;35")]
    public async Task Evaluate_LogicalPredicate_RaisesTheBudgetErrorAtTheRecordedPoint(
        string expression,
        long limit,
        string expected
    ) => await Assert.That(Observe(expression, Lines, limit)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/t/c = 'S' and it]", ";47")]
    [Arguments("/r/l[it/t/c = 'S' or it/t/c = 'Z']", "aSZ|bZ|eSE|hS;73")]
    [Arguments("/r/l[it and it/t/c = 'S']", ";54")]
    [Arguments("/r/l[not(it/t/c = 'S')]", "aSZ|bZ|c|d|eSE|f|g|hS;55")]
    [Arguments("/r/l[not(it/t/c)]", "c|d|f;45")]
    [Arguments("/r/l[not(it)]", "d;34")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", ";47")]
    [Arguments("/r/l[not(it/x) and it/t/c != 'S']", "aSZ|bZ|g|hS;56")]
    [Arguments("/r/l[it and not(x)]", "aSZ|bZ|c|eSE|f|g|hS;33")]
    [Arguments("/r/l[it/t/c = 1 or it]", "error:XPTY0004;11")]
    [Arguments("/r/l[. = 'aSZ' or not(it)]", "aSZ|d;40")]
    [Arguments("/r/l[it/t/c = 'Z' or it/@k]", "aSZ|bZ|eSE|f|hS;49")]
    [Arguments("/r/l[not(it/t/c = 'S' and it)]", "aSZ|bZ|c|d|eSE|f|g|hS;55")]
    [Arguments("/r/l[it/t/c = 'S' or not(it/x)]", "aSZ|bZ|c|d|f|g|hS;63")]
    [Arguments("/r/l[it/@k or not(it/t/c)]", "c|d|f;50")]
    public async Task Evaluate_LogicalPredicate_WithATypedAnnotationSource_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) =>
        await Assert
            .That(Observe(expression, Lines, 1_000_000, annotations: new ShiftedAnnotations()))
            .IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/t/c = 'S' and it]", "aSZ|eSE|hS;48")]
    [Arguments("/r/l[it/t/c = 'S' or it/t/c = 'Z']", "aSZ|bZ|eSE|hS;56")]
    [Arguments("/r/l[it and it/t/c = 'S']", "aSZ|eSE|hS;52")]
    [Arguments("/r/l[not(it/t/c = 'S')]", "bZ|c|d|f|g;53")]
    [Arguments("/r/l[not(it/t/c)]", "c|d|f;45")]
    [Arguments("/r/l[not(it)]", "d;34")]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", "aSZ|hS;52")]
    [Arguments("/r/l[not(it/x) and it/t/c != 'S']", "aSZ|bZ|g;57")]
    [Arguments("/r/l[it and not(x)]", "aSZ|bZ|c|eSE|f|g|hS;33")]
    [Arguments("/r/l[it/t/c = 1 or it]", "error:FORG0001;11")]
    [Arguments("/r/l[. = 'aSZ' or not(it)]", "aSZ|d;40")]
    [Arguments("/r/l[it/t/c = 'Z' or it/@k]", "aSZ|bZ|f;53")]
    [Arguments("/r/l[not(it/t/c = 'S' and it)]", "bZ|c|d|f|g;56")]
    [Arguments("/r/l[it/t/c = 'S' or not(it/x)]", "aSZ|bZ|c|d|eSE|f|g|hS;54")]
    [Arguments("/r/l[it/@k or not(it/t/c)]", "c|d|f;50")]
    public async Task Evaluate_LogicalPredicate_WithADefaultCollation_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, Lines, 1_000_000, CaseBlindStatics())).IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[it/t/c = 'S' and not(it/x)]", "aSZ|hS;52")]
    [Arguments("/r/l[not(it)]", "d;34")]
    [Arguments("/r/l[it and it/t]", "aSZ|bZ|eSE|f|g|hS;39")]
    [Arguments("/r/l[it/t/c = 'S' or it/@k]", "aSZ|eSE|f|hS;50")]
    public async Task Evaluate_LogicalPredicate_InCompatibilityMode_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) =>
        await Assert
            .That(Observe(expression, Lines, 1_000_000, ApiFixture.Builder().WithXPath10Compatibility(true).Build()))
            .IsEqualTo(expected);

    [Test]
    [Arguments("/r/l[not(it)]", "aSZ|bZ|c|d|eSE|f|g|hS;34")]
    [Arguments("/r/l[not(it) and it]", "aSZ|bZ|c|eSE|f|g|hS;41")]
    [Arguments("/r/l[it and not(x)]", "aSZ|bZ|c|eSE|f|g|hS;33")]
    public async Task Evaluate_LogicalPredicate_WithAHostFunctionNamedNot_DeliversTheRecordedNodesAndWork(
        string expression,
        string expected
    ) => await Assert.That(Observe(expression, Lines, 1_000_000, HostNotStatics())).IsEqualTo(expected);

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
