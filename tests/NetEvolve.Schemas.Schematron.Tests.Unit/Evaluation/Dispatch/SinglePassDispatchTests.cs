namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Dispatch;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Evaluation.Dispatch;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternModel;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternTree;

/// <summary>All active patterns are matched in one traversal with a rule index, with the fired rules and their order of naive matching (SCH-72).</summary>
public class SinglePassDispatchTests
{
    private static readonly string[] Contexts = ["a", "b", "c", "*", "@x", "@y", "@*", "text()", "/", "node()"];

    [Test]
    public async Task Traversals_TenActivePatterns_OnePass()
    {
        var patterns = new SchematronPatternBase[10];
        for (var i = 0; i < patterns.Length; i++)
        {
            patterns[i] = Pattern($"p{i}", Rule($"r{i}", "a", Fails($"m{i}")));
        }

        using var h = new PatternHarness(Schema(patterns), E("r", E("a"), E("b", E("a"))));

        _ = h.Evaluate();

        await Assert.That(h.Evaluator.Traversals).IsEqualTo(1);
        await Assert.That(h.Log.Rules.Count).IsEqualTo(20);
    }

    [Test]
    public async Task Traversals_PerPatternPasses_AreOneEach()
    {
        var schema = Schema(Pattern("p1", Rule("r1", "a")), Pattern("p2", Rule("r2", "b")));
        using var h = new PatternHarness(schema, E("r", E("a")));

        foreach (var set in h.Sets)
        {
            _ = h.Evaluator.Evaluate([set], h.Document);
        }

        await Assert.That(h.Evaluator.Traversals).IsEqualTo(2);
    }

    [Test]
    public async Task Traversals_SinglePattern_OnePass()
    {
        using var h = new PatternHarness(Schema(Pattern("p", Rule("r", "a"))), E("r", E("a")));

        _ = h.Evaluate();

        await Assert.That(h.Evaluator.Traversals).IsEqualTo(1);
    }

    [Test]
    public async Task Dispatch_WildcardAndNonElementContexts_AreStillMatched()
    {
        var schema = Schema(
            Pattern("p1", Rule("r1", "*", Fails("e"))),
            Pattern("p2", Rule("r2", "@*", Fails("a"))),
            Group("g3", Rule("r3", "text()", Fails("t")), Rule("r4", "/", Fails("d"))),
            Pattern("p5", Rule("r5", "node()", Fails("n")))
        );
        using var h = new PatternHarness(schema, E("r", A("x", "1"), E("a"), "t"));

        _ = h.Evaluate();

        await Assert.That(h.Log.Fired).IsEqualTo("r1,r1,r2,r4,r3,r5,r5,r5");
        await Assert.That(h.Evaluator.Traversals).IsEqualTo(1);
    }

    [Test]
    public async Task Dispatch_NamedContexts_AreOnlyAskedForTheirCandidates()
    {
        var schema = Schema(
            Pattern("p1", Rule("r1", "a")),
            Pattern("p2", Rule("r2", "b")),
            Pattern("p3", Rule("r3", "@x"))
        );
        using var h = new PatternHarness(schema, E("r", E("a", A("x", "1")), E("a"), E("b"), E("c")));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        _ = evaluator.Evaluate(sets, h.Document);

        // Two a elements, one b element, and one x attribute: nothing else is a candidate of a context.
        await Assert.That(h.Matcher.MatchCalls).IsEqualTo(4);
        await Assert.That(h.Log.Fired).IsEqualTo("r1,r1,r2,r3");
        await Assert.That(evaluator.Traversals).IsEqualTo(1);
    }

    [Test]
    public async Task Dispatch_RulesOfOnePattern_AreOnlyAskedForTheirNames()
    {
        var schema = Schema(Group("g", Rule("r1", "a"), Rule("r2", "b"), Rule("r3", "@x"), Rule("r4", "c")));
        using var h = new PatternHarness(schema, E("r", E("a", A("x", "1")), E("b"), E("b")));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        _ = evaluator.Evaluate(sets, h.Document);

        // One a, two b, and one x: each node is matched by the one rule that names it.
        await Assert.That(h.Matcher.MatchCalls).IsEqualTo(4);
        await Assert.That(h.Log.Fired).IsEqualTo("r1,r3,r2,r2");
    }

    [Test]
    public async Task Candidates_NamedRuleAndFallbackRule_AreMergedInRuleOrder()
    {
        var schema = Schema(
            Group("g", Rule("r1", "b"), Rule("r2", "*"), Rule("r3", "a"), Rule("r4", "a")),
            Pattern("p", Rule("r5", "c"))
        );
        using var h = new PatternHarness(schema, E("r"));
        _ = NamedContexts.Evaluator(h, out var sets);

        var table = new DispatchTable(sets);
        var a = table.Candidates(DispatchTable.PositionOf(QueryNodeKinds.Element), new XPathQName(string.Empty, "a"));
        var other = table.Candidates(
            DispatchTable.PositionOf(QueryNodeKinds.Element),
            new XPathQName(string.Empty, "z")
        );

        await Assert.That(a!.Sets).IsEquivalentTo([0]);
        await Assert.That(a.Rules[0]).IsEquivalentTo([1, 2, 3]);
        await Assert.That(other!.Sets).IsEquivalentTo([0]);
        await Assert.That(other.Rules[0]).IsEquivalentTo([1]);
    }

    [Test]
    public async Task Evaluate_SinglePatternWithTable_UsesTheIndexAndFiresTheSame()
    {
        var schema = Schema(Pattern("p", Rule("r1", "a", Fails("m")), Rule("r2", "*", Fails("n"))));
        using var h = new PatternHarness(schema, E("r", E("a"), E("b")));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        _ = evaluator.Evaluate(sets, h.Document, new DispatchTable(sets));

        await Assert.That(h.Log.Fired).IsEqualTo("r2,r1,r2");
        await Assert.That(evaluator.Traversals).IsEqualTo(1);
    }

    [Test]
    public async Task Evaluate_SinglePatternWithTable_VisitsOnlyCandidateNodes()
    {
        var schema = Schema(Pattern("p", Rule("r1", "a", Fails("m"))));
        using var h = new PatternHarness(schema, E("r", E("a"), E("b"), E("c")));
        var budget = new EvaluationBudget(1_000);
        var evaluator = NamedContexts.Evaluator(h, out var sets, budget);

        _ = evaluator.Evaluate(sets, h.Document, new DispatchTable(sets));

        // One unit per visited node plus one per fired rule: the bucket path visits only the element a (old path: 5 nodes, 6 units).
        await Assert.That(h.Log.Fired).IsEqualTo("r1");
        await Assert.That(budget.Used).IsEqualTo(2);
    }

    [Test]
    public async Task Dispatch_NameTestAndFallbackInOnePattern_UnionOfBoth()
    {
        var schema = Schema(Group("g", Rule("r1", "a"), Rule("r2", "*")), Pattern("p", Rule("r3", "c")));
        using var h = new PatternHarness(schema, E("r", E("a"), E("b"), E("c")));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        _ = evaluator.Evaluate(sets, h.Document);

        await Assert.That(h.Log.Fired).IsEqualTo("r2,r1,r2,r2,r2,r3");
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    [Arguments(9)]
    [Arguments(10)]
    [Arguments(11)]
    [Arguments(12)]
    [Arguments(13)]
    [Arguments(14)]
    [Arguments(15)]
    [Arguments(16)]
    [Arguments(17)]
    [Arguments(18)]
    [Arguments(19)]
    [Arguments(20)]
    public async Task Dispatch_GeneratedSchemasAndDocuments_FireTheSameRulesInTheSameOrderAsNaiveMatching(int seed)
    {
        var random = new Random(seed);
        var schema = GenerateSchema(random);
        var document = GenerateElement(random, 0);

        using var naive = new PatternHarness(schema, document);
        foreach (var set in naive.Sets)
        {
            _ = naive.Evaluator.Evaluate([set], naive.Document);
        }

        using var indexed = new PatternHarness(schema, document);
        _ = indexed.Evaluate();

        using var named = new PatternHarness(schema, document);
        var evaluator = NamedContexts.Evaluator(named, out var sets);
        _ = evaluator.Evaluate(sets, named.Document);

        await Assert.That(indexed.Log.Sequence).IsEqualTo(naive.Log.Sequence);
        await Assert.That(named.Log.Sequence).IsEqualTo(naive.Log.Sequence);
        await Assert.That(indexed.Evaluator.Traversals).IsEqualTo(1);
        await Assert.That(naive.Evaluator.Traversals).IsEqualTo(naive.Sets.Count);
    }

    [Test]
    public async Task Dispatch_MoreCandidatesThanTheInitialCapacity_AreAllVisited()
    {
        var schema = Schema(
            Pattern("p1", Rule("r1", "item")),
            Pattern("p2", Rule("r2", "@*")),
            Pattern("p3", Rule("r3", "x"))
        );
        using var h = new PatternHarness(schema, Wide(700));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        _ = evaluator.Evaluate(sets, h.Document);

        await Assert.That(h.Log.Rules.Count).IsEqualTo(700);
        await Assert.That(h.Matcher.MatchCalls).IsEqualTo(700);
    }

    [Test]
    public async Task Cancellation_BeforeTheTraversal_Throws()
    {
        using var source = new CancellationTokenSource();
        var schema = Schema(Pattern("p1", Rule("r1", "a")), Pattern("p2", Rule("r2", "b")));
        using var h = new PatternHarness(schema, E("r", E("a")), cancellationToken: source.Token);
#if NET8_0_OR_GREATER
        await source.CancelAsync();
#else
        source.Cancel();
#endif

        await Assert.That(() => _ = h.Evaluate()).Throws<OperationCanceledException>();
        await Assert.That(h.Log.Events).IsEmpty();
    }

    [Test]
    public async Task Build_CanceledToken_Throws()
    {
        using var source = new CancellationTokenSource();
        var schema = Schema(Pattern("p1", Rule("r1", "a")), Pattern("p2", Rule("r2", "b")));
        using var h = new PatternHarness(schema, E("r", E("a")));
#if NET8_0_OR_GREATER
        await source.CancelAsync();
#else
        source.Cancel();
#endif

        await Assert
            .That(() => DispatchIndex.Build(new DispatchTable(h.Sets), h.Document.Node, source.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Build_NullSets_Throws()
    {
        var tree = BuildChain(1);

        await Assert
            .That(() => DispatchIndex.Build(null!, tree.Node, CancellationToken.None))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Build_EmptyRoot_Throws()
    {
        using var h = new PatternHarness(Schema(Pattern("p", Rule("r", "a"))), E("r"));

        await Assert
            .That(() => DispatchIndex.Build(new DispatchTable(h.Sets), default, CancellationToken.None))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Build_NoCandidate_IsEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var schema = Schema(Pattern("p1", Rule("r1", "a")), Pattern("p2", Rule("r2", "b")));
        using var h = new PatternHarness(schema, E("r", E("c")));
        _ = NamedContexts.Evaluator(h, out var sets);

        using var index = DispatchIndex.Build(new DispatchTable(sets), h.Document.Node, cancellationToken);

        await Assert.That(index.Count).IsEqualTo(0);
    }

    private static SchematronSchema GenerateSchema(Random random)
    {
        var patterns = new SchematronPatternBase[random.Next(2, 7)];
        for (var p = 0; p < patterns.Length; p++)
        {
            var rules = new SchematronRule[random.Next(1, 4)];
            for (var r = 0; r < rules.Length; r++)
            {
                var context = Contexts[random.Next(Contexts.Length)];
                rules[r] = Rule($"p{p}r{r}", context, Holds());
            }

            patterns[p] = random.Next(3) == 0 ? Group($"p{p}", rules) : Pattern($"p{p}", rules);
        }

        return Schema(patterns);
    }

    private static PatternElement GenerateElement(Random random, int depth)
    {
        string[] names = ["a", "b", "c", "d"];
        var content = new List<object>();
        if (random.Next(2) == 0)
        {
            content.Add(A("x", "1"));
        }

        if (random.Next(3) == 0)
        {
            content.Add(A("y", "2"));
        }

        var children = depth >= 3 ? 0 : random.Next(0, 4);
        for (var i = 0; i < children; i++)
        {
            content.Add(random.Next(4) == 0 ? "t" : GenerateElement(random, depth + 1));
        }

        return E(names[random.Next(names.Length)], [.. content]);
    }
}
