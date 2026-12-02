namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Tests.Unit.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

public class RegexProgramCountersTests
{
    private static readonly RegexStepLimits Limits = RegexStepLimits.Default;
    private static readonly RegexSyntax XsdSyntax = new(RegexDialect.Xsd, NameEdition.Xml10FifthEdition);

    private static readonly string[] XsdPatterns =
    [
        "a{2,5}b?",
        "(a|b){3,6}c",
        "(ab?){2,4}",
        "((a|b){2,3}c){1,2}",
        "a{3,}b",
        "(a?){2,3}b",
        "(a*){2,4}",
        "(a|bc){2}",
        "(a{2,3}b?){2,3}",
        "[ab]{0,4}c{2}",
    ];

    private static readonly string[] XPathPatterns =
    [
        "a{2,5}b?",
        "a{2,4}?",
        "(ab?){1,3}?c?",
        "(a|b){3,}c",
        "((a|b){2,3}c){1,2}",
        "(a?){2,3}b",
        "(a*){2,4}b",
        "^(a|b){2,4}$",
        "(a|b)\\1{2,3}",
        "(a+)\\1{1,3}c",
    ];

    private static RegexTree Tree(string pattern, RegexDialect dialect) =>
        dialect == RegexDialect.Xsd ? RegexParser.Parse(pattern.AsSpan(), XsdSyntax).Tree! : XPathRegex.Tree(pattern);

    private static RegexProgram Compile(string pattern, RegexDialect dialect, int threshold)
    {
        var error = RegexProgram.TryCompile(Tree(pattern, dialect), threshold, out var program);
        return error == RegexError.None ? program! : throw new InvalidOperationException(error.ToString());
    }

    private static RegexProgram Natural(string pattern, RegexDialect dialect) =>
        Compile(pattern, dialect, RegexProgram.MaxProgramSize);

    private static List<string> Inputs(string alphabet, int maxLength)
    {
        var all = new List<string> { string.Empty };
        var frontier = new List<string> { string.Empty };
        for (var length = 1; length <= maxLength; length++)
        {
            var next = new List<string>();
            foreach (var prefix in frontier)
            {
                foreach (var c in alphabet)
                {
                    next.Add(prefix + c);
                }
            }

            all.AddRange(next);
            frontier = next;
        }

        return all;
    }

    [Test]
    public async Task EmptyBodyLargeCount_Xsd_KeepsTheSmallExpandedProgram()
    {
        var program = Compile("(){2,100000000}a", RegexDialect.Xsd, RegexProgram.MaxProgramSize);

        await Assert.That(program.UsesCounters).IsFalse();
        await Assert.That(program.Match("a", Limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match("b", Limits)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    public async Task LargeCountedRepeat_Xsd_CompilesAndMatchesAtItsBounds()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Char('a'), 1, 1_000_000));
        var program = t.Compile();

        await Assert.That(program.UsesCounters).IsTrue();
        await Assert.That(program.Match("a", Limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match(new string('a', 700), Limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match("", Limits)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match("ab", Limits)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    [Arguments(199_999, RegexMatchResult.NoMatch)]
    [Arguments(200_000, RegexMatchResult.Match)]
    [Arguments(200_001, RegexMatchResult.NoMatch)]
    public async Task LargeExactCount_Xsd_CountsExactly(int length, RegexMatchResult expected)
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Char('a'), 200_000, 200_000));

        await Assert.That(t.Compile().Match(new string('a', length), Limits)).IsEqualTo(expected);
    }

    [Test]
    public async Task LargeMinimumWithoutMaximum_Xsd_SaturatesAtTheMinimum()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Char('a'), 150_000, RegexNode.Unbounded));
        var program = t.Compile();

        await Assert.That(program.Match(new string('a', 149_999), Limits)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match(new string('a', 150_000), Limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match(new string('a', 150_050), Limits)).IsEqualTo(RegexMatchResult.Match);
    }

    [Test]
    public async Task NestedLargeCounts_Xsd_CompileAndMatch()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Repeat(t.Char('a'), 1, 1000), 1, 1000));
        var program = t.Compile();

        await Assert.That(program.UsesCounters).IsTrue();
        await Assert.That(program.Match(new string('a', 40), Limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match("", Limits)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match("aab", Limits)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    public async Task NestedLargeCounts_OnALongInput_AbortAtTheStepCeiling()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Repeat(t.Char('a'), 1, 1000), 1, 1000));
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(100_000);

        await Assert.That(t.Compile().Match(new string('a', 2500), limits)).IsEqualTo(RegexMatchResult.Aborted);
    }

    [Test]
    public async Task LargeCountedRepeat_BeyondTheStepCeiling_Aborts()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Repeat(t.Char('a'), 1, 1_000_000));
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(1_000);

        await Assert.That(t.Compile().Match(new string('a', 5_000), limits)).IsEqualTo(RegexMatchResult.Aborted);
    }

    [Test]
    public async Task AbortedMatch_ReportsTheSameStepsEveryTime()
    {
        var t = new TreeBuilder();
        t.WithRoot(t.Concat(t.Repeat(t.Char('a'), 0, RegexNode.Unbounded), t.Repeat(t.Char('a'), 1, 1_000_000)));
        var program = t.Compile();
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(50_000);
        var input = new string('a', 5_000);

        var first = program.Match(input, limits, out var firstSteps);
        var second = program.Match(input, limits, out var secondSteps);

        await Assert.That(first).IsEqualTo(RegexMatchResult.Aborted);
        await Assert.That(second).IsEqualTo(RegexMatchResult.Aborted);
        await Assert.That(firstSteps).IsEqualTo(secondSteps);
        await Assert.That(firstSteps).IsEqualTo(50_000L);
    }

    [Test]
    public async Task LargeCountedRepeat_XPath_FindsTheLeftmostGreedyAndReluctantMatch()
    {
        var greedy = Natural("a{2,3000000}", RegexDialect.XPath);
        var reluctant = Natural("a{2,3000000}?", RegexDialect.XPath);

        await Assert.That(greedy.UsesCounters).IsTrue();
        await Assert
            .That(greedy.Find("xaaay", 0, Limits, out var index, out var length))
            .IsEqualTo(RegexMatchResult.Match);
        await Assert.That(index).IsEqualTo(1);
        await Assert.That(length).IsEqualTo(3);
        await Assert.That(reluctant.Find("xaaay", 0, Limits, out index, out length)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(index).IsEqualTo(1);
        await Assert.That(length).IsEqualTo(2);
        await Assert.That(greedy.Find("xay", 0, Limits, out _, out _)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    public async Task LargeCountedRepeat_WithABackReference_RunsOnTheBacktrackingMachine()
    {
        var program = Natural("(a)\\1{2,2000000}", RegexDialect.XPath);

        await Assert.That(program.UsesCounters).IsTrue();
        await Assert
            .That(program.Find("xaaaay", 0, Limits, out var index, out var length))
            .IsEqualTo(RegexMatchResult.Match);
        await Assert.That(index).IsEqualTo(1);
        await Assert.That(length).IsEqualTo(4);
        await Assert.That(program.Find("xaay", 0, Limits, out _, out _)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    public async Task SmallCountedRepeat_KeepsTheExpandedProgram()
    {
        await Assert.That(Natural("a{2,5}b?", RegexDialect.Xsd).UsesCounters).IsFalse();
        await Assert.That(Natural("a{2,5}b?", RegexDialect.XPath).UsesCounters).IsFalse();
    }

    [Test]
    public async Task ForcedCounters_Xsd_AnswerLikeTheExpandedProgram()
    {
        var inputs = Inputs("abc", 7);
        foreach (var pattern in XsdPatterns)
        {
            var expanded = Natural(pattern, RegexDialect.Xsd);
            var counted = Compile(pattern, RegexDialect.Xsd, 0);
            await Assert.That(counted.UsesCounters).IsTrue();
            foreach (var input in inputs)
            {
                await Assert.That(counted.Match(input, Limits)).IsEqualTo(expanded.Match(input, Limits));
            }
        }
    }

    [Test]
    public async Task ForcedCounters_XPath_FindTheSameMatchAsTheExpandedProgram()
    {
        var inputs = Inputs("abc", 7);
        foreach (var pattern in XPathPatterns)
        {
            var expanded = Natural(pattern, RegexDialect.XPath);
            var counted = Compile(pattern, RegexDialect.XPath, 0);
            await Assert.That(counted.UsesCounters).IsTrue();
            foreach (var input in inputs)
            {
                var expectedResult = expanded.Find(input, 0, Limits, out var expectedIndex, out var expectedLength);
                var result = counted.Find(input, 0, Limits, out var index, out var length);
                await Assert.That(result).IsEqualTo(expectedResult);
                await Assert.That(index).IsEqualTo(expectedIndex);
                await Assert.That(length).IsEqualTo(expectedLength);
            }
        }
    }
}
