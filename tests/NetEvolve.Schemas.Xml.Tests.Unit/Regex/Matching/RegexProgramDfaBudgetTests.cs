namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>The memory of the automaton cache is bounded by the counters its states hold, not by the number of states.</summary>
public class RegexProgramDfaBudgetTests
{
    // The budget of the cache plus the counters of the one state that may cross it.
    private const long CounterBudget = (1L << 17) + 50_000;

    private static RegexProgram Compile(string pattern)
    {
        var syntax = new RegexSyntax(RegexDialect.Xsd, NameEdition.Xml10FifthEdition);
        var parsed = RegexParser.Parse(pattern.AsSpan(), syntax);
        _ = RegexProgram.TryCompile(parsed.Tree!, out var program);
        return program!;
    }

    [Test]
    public async Task Match_LargeProgram_KeepsTheCachedCountersWithinTheBudget()
    {
        var program = Compile("(a?){49999}");
        var input = new string('a', 300);

        var result = program.Match(input, RegexStepLimits.Default);

        await Assert.That(result).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.DfaCounterTotal).IsLessThanOrEqualTo(CounterBudget);
    }

    [Test]
    public async Task Match_LargeProgram_AnswersLikeTheSimulationOnceTheBudgetIsSpent()
    {
        var program = Compile("(a?){49999}b");
        var input = new string('a', 300);

        await Assert.That(program.Match(input, RegexStepLimits.Default)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match(input + "b", RegexStepLimits.Default)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match(input, RegexStepLimits.Default, out _)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    public async Task Match_SmallProgram_StillUsesTheAutomaton()
    {
        var program = Compile("[a-c]+x");

        await Assert.That(program.Match("abcx", RegexStepLimits.Default)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.DfaCounterTotal).IsGreaterThan(0L);
    }

    [Test]
    public async Task Match_ManyStates_StopsBuildingAtTheStateCap()
    {
        var program = Compile("(a|b)*a(a|b){12}");
        var input = string.Concat(Enumerable.Range(0, 4_000).Select(i => (i * 7919 % 3) == 0 ? "a" : "b"));

        var result = program.Match(input, RegexStepLimits.Default);
        var reference = program.Match(input, RegexStepLimits.Default, out _);

        await Assert.That(result).IsEqualTo(reference);
        await Assert.That(program.DfaCounterTotal).IsGreaterThan(0L);
    }

    [Test]
    public async Task DfaCounterTotal_OfAProgramWithoutTheAutomaton_IsZero()
    {
        var syntax = new RegexSyntax(RegexDialect.XPath, NameEdition.Xml10FifthEdition);
        var parsed = RegexParser.Parse("(a)\\1".AsSpan(), syntax);
        _ = RegexProgram.TryCompile(parsed.Tree!, out var program);

        await Assert.That(program!.IsDeterministic).IsFalse();
        await Assert.That(program.DfaCounterTotal).IsEqualTo(0L);
    }
}
