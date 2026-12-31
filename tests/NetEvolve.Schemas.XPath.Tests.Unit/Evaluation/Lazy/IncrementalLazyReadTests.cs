namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Lazy;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The operations that read an unbounded lazy sequence (<c>fn:generate</c>) only as far as the result needs (#3390): every expression
/// below would not end if it read the source to its end, so the work budget of the evaluation stops it when it does.
/// </summary>
public class IncrementalLazyReadTests
{
    private const string Naturals = "generate(1, fn { . + 1 })";

    private static string Bounded(string expression, XPathVersion version = XPathVersion.V40, int budget = 10_000)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic, version, XPathOptimizations.All)
            ?? throw new System.InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(budget) };
        try
        {
            return ArithmeticFixture.Describe(compiled.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("(" + Naturals + ")[1 to 3]", "integer:1, integer:2, integer:3")]
    [Arguments("(" + Naturals + ")[2 to 4]", "integer:2, integer:3, integer:4")]
    [Arguments("(" + Naturals + ")[3 to 3]", "integer:3")]
    [Arguments("(" + Naturals + ")[0 to 2]", "integer:1, integer:2")]
    [Arguments("(" + Naturals + ")[5 to 1]", "()")]
    [Arguments("(" + Naturals + ")[-5 to -1]", "()")]
    [Arguments(
        "(generate([1,1], fn { [?2, ?1 + ?2] })?1)[1 to 10]",
        "integer:1, integer:1, integer:2, integer:3, integer:5, integer:8, integer:13, integer:21, integer:34, integer:55"
    )]
    public async Task NumericSequencePredicate_OverAnUnboundedSource_ReadsOnlyTheNeededPrefix(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(10, 20, 30, 40)[2 to 3]", "integer:20, integer:30")]
    [Arguments("(10, 20, 30)[(1, 3)]", "integer:10, integer:30")]
    [Arguments("(10, 20, 30)[(3, 1)]", "integer:10, integer:30")]
    [Arguments("(10, 20, 30)[(2.0, 5)]", "integer:20")]
    [Arguments("(10, 20, 30)[0 to 1]", "integer:10")]
    [Arguments("(10, 20, 30)[-2 to 0]", "()")]
    [Arguments("(10, 20, 30)[(1, 'x')]", "FORG0006")]
    [Arguments("let $r := (1, 2) return (10, 20, 30)[$r]", "integer:10, integer:20")]
    public async Task NumericSequencePredicate_UnderXPath40_SelectsTheListedPositions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(10, 20, 30)[1 to 2]")]
    [Arguments("(10, 20, 30)[(1, 3)]")]
    public async Task NumericSequencePredicate_UnderXPath31_StillRaisesForg0006(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression, XPathVersion.V31)).IsEqualTo("FORG0006");
    }

    [Test]
    [Arguments(Naturals + "?*", "XPTY0004")]
    public async Task Lookup_OverAnUnboundedSource_ReportsErrorsOfTheItemsItReads(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded("head(" + expression + ")")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("head(generate(map { 'a': 1 }, fn { map { 'a': ?a + 1 } })?a)", "integer:1")]
    [Arguments("subsequence(generate(map { 'a': 1 }, fn { map { 'a': ?a + 1 } })?a, 3, 2)", "integer:3, integer:4")]
    [Arguments("generate([1, 2], fn { [?2, ?1 + ?2] })?1 => subsequence(2, 2)", "integer:2, integer:3")]
    [Arguments("generate([1, 2], fn { [?2, ?1 + ?2] })?(1) => head()", "integer:1")]
    public async Task Lookup_OverAnUnboundedSource_ReadsOnlyTheNeededItems(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task TakeWhile_OverAnUnboundedSource_StopsAtTheFirstFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Bounded("take-while(" + Naturals + ", fn { . lt 5 })"))
            .IsEqualTo("integer:1, integer:2, integer:3, integer:4");
    }

    [Test]
    public async Task RandomNumberSequence_TakenWhileBelowABound_Ends(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Bounded(
            "count(generate(random-number-generator(), fn { ?next() })?number => take-while(fn { . lt 0.9 }))"
        );

        await Assert.That(result).StartsWith("integer:");
    }

    private const string Finite = "generate(1, fn($s, $p) { ($s + 1)[$p lt 3] })";
    private const string Cycle = "generate(1, fn { . mod 3 + 1 })";

    [Test]
    [Arguments("head(" + Naturals + " ! (. * 2))", "integer:2")]
    [Arguments("subsequence(" + Naturals + " ! (. * 2), 2, 2)", "integer:4, integer:6")]
    [Arguments("subsequence(" + Naturals + " ! (position() + .), 1, 3)", "integer:2, integer:4, integer:6")]
    [Arguments("subsequence(" + Naturals + " ! (., -.), 1, 4)", "integer:1, integer:-1, integer:2, integer:-2")]
    [Arguments("head(" + Naturals + " ! ())", "{urn:netevolve:schemas:xpath}XP0010")]
    [Arguments("head(" + Naturals + " ! 'x')", "string:x")]
    public async Task SimpleMap_OverAnUnboundedSource_ReadsOnlyTheNeededItems(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for $x in 1 to 3 return sum(" + Finite + " ! (. + $x))", "integer:9, integer:12, integer:15")]
    [Arguments("let $x := 10 return (" + Finite + " ! (. + $x))", "integer:11, integer:12, integer:13")]
    [Arguments(
        "let $f := fn($x) { " + Finite + " ! (. + $x) } return ($f(10), $f(20))",
        "integer:11, integer:12, integer:13, integer:21, integer:22, integer:23"
    )]
    [Arguments(Finite + " ! last()", "integer:3, integer:3, integer:3")]
    [Arguments(Finite + " ! (position() * 10)", "integer:10, integer:20, integer:30")]
    [Arguments(
        "let $s := " + Finite + " ! (. * 2) return (count($s), sum($s), count($s))",
        "integer:3, integer:12, integer:3"
    )]
    [Arguments("(1 to 3) ! (. * 2)", "integer:2, integer:4, integer:6")]
    public async Task SimpleMap_WhenTheRightSideReadsTheEnvironment_KeepsItsResult(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task SimpleMap_OverAnUnboundedSource_StopsAtTheSequenceSizeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile(
            "count(" + Naturals + " ! .)",
            out _,
            XPathVersion.V40,
            XPathOptimizations.All
        )!;
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(100);

        var exception = Assert.Throws<XPathException>(() => _ = compiled.Evaluate(context));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }

    [Test]
    [Arguments("slice(" + Naturals + ", 2, 4)", "integer:2, integer:3, integer:4")]
    [Arguments("slice(" + Naturals + ", 1, 7, 3)", "integer:1, integer:4, integer:7")]
    [Arguments("slice(" + Naturals + ", 3, 3)", "integer:3")]
    [Arguments("slice(" + Naturals + ", 4, 2)", "integer:4, integer:3, integer:2")]
    [Arguments("subsequence(slice(" + Naturals + ", 3), 1, 2)", "integer:3, integer:4")]
    [Arguments("subsequence(slice(" + Naturals + ", (), (), 2), 1, 3)", "integer:1, integer:3, integer:5")]
    [Arguments("subsequence(slice(" + Naturals + ", 2, (), 3), 1, 3)", "integer:2, integer:5, integer:8")]
    [Arguments("head(slice(" + Naturals + "))", "integer:1")]
    public async Task Slice_OverAnUnboundedSource_ReadsOnlyTheNeededItems(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Slice_OverALazySource_SelectsWhatTheSameItemsInAnArraySelect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The source is lazy in the first operand and an array in the second one (reverse reads its input and builds an array).
        const string expression = """
            let $source := fn($n) { generate(1, fn($s, $p) { ($s + 1)[$p lt $n] }) }
            return for $n in 0 to 6, $a in -4 to 7, $b in -4 to 7, $c in -3 to 3
                return if (deep-equal(slice($source($n), $a, $b, $c), slice(reverse(reverse($source($n))), $a, $b, $c)))
                    then ()
                    else string-join(($n, $a, $b, $c) ! string(), ' ')
            """;

        await Assert.That(Bounded(expression, XPathVersion.V40, budget: 2_000_000)).IsEqualTo("()");
    }

    [Test]
    [Arguments("subsequence(index-of(" + Cycle + ", 2), 1, 3)", "integer:2, integer:5, integer:8")]
    [Arguments("head(index-of(" + Naturals + ", 5))", "integer:5")]
    [Arguments("index-of(" + Finite + ", 3)", "integer:3")]
    [Arguments("index-of(" + Finite + ", 9)", "()")]
    [Arguments(
        "subsequence(index-of(" + Cycle + ", 3, 'http://www.w3.org/2005/xpath-functions/collation/codepoint'), 1, 2)",
        "integer:3, integer:6"
    )]
    public async Task IndexOf_OverAnUnboundedSource_ReadsOnlyTheNeededItems(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("subsequence(index-where(" + Cycle + ", fn { . = 2 }), 1, 3)", "integer:2, integer:5, integer:8")]
    [Arguments("head(index-where(" + Naturals + ", fn { . gt 4 }))", "integer:5")]
    [Arguments("subsequence(index-where(" + Naturals + ", fn($v, $p) { $p mod 3 = 0 }), 1, 2)", "integer:3, integer:6")]
    [Arguments("index-where(" + Finite + ", fn { . gt 1 })", "integer:2, integer:3")]
    [Arguments("index-where(" + Finite + ", fn { . gt 7 })", "()")]
    public async Task IndexWhere_OverAnUnboundedSource_ReadsOnlyTheNeededItems(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(" + Finite + ")[(1, 3)]", "integer:1, integer:3")]
    [Arguments("(" + Finite + ")[(3, 1)]", "integer:1, integer:3")]
    [Arguments("(" + Finite + ")[(2, 9)]", "integer:2")]
    [Arguments("(" + Finite + ")[1 to 2][2]", "integer:2")]
    public async Task NumericSequencePredicate_OverAFiniteLazySource_SelectsTheListedPositions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Bounded(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Lookup_OverAnUnboundedSource_StopsAtTheSequenceSizeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile(
            "count(generate(map { 'a': 1 }, fn { . })?a)",
            out _,
            XPathVersion.V40,
            XPathOptimizations.All
        )!;
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(100);

        var exception = Assert.Throws<XPathException>(() => _ = compiled.Evaluate(context));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }
}
