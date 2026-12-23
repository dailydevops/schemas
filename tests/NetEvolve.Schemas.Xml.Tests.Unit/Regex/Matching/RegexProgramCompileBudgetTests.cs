namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>The compile time of nested counted repeats is bounded by the size of the tree, not by its repetition.</summary>
public class RegexProgramCompileBudgetTests
{
    private static RegexError TryCompile(string pattern, out RegexProgram? program)
    {
        var syntax = new RegexSyntax(RegexDialect.Xsd, NameEdition.Xml10FifthEdition);
        var parsed = RegexParser.Parse(pattern.AsSpan(), syntax);
        return RegexProgram.TryCompile(parsed.Tree!, out program);
    }

    [Test]
    public async Task TryCompile_NestedRepeatsOverEmptyGroups_StopsWithLimitExceededQuickly()
    {
        var inner = string.Concat(Enumerable.Repeat("()", 1_950)) + "a";
        var pattern = new string('(', 29) + inner + string.Concat(Enumerable.Repeat("){1}", 29));
        pattern = "(" + pattern + "){99999}";

        var watch = Stopwatch.StartNew();
        var error = TryCompile(pattern, out var program);
        watch.Stop();

        await Assert.That(error).IsEqualTo(RegexError.LimitExceeded);
        await Assert.That(program).IsNull();
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }

    [Test]
    public async Task TryCompile_NestedRepeats_StillCompilesAndMatches()
    {
        var error = TryCompile("((a{2}){3}b?){2}", out var program);

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(program!.Match("aaaaaaaaaaaa", RegexStepLimits.Default)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match("aaaaaaaaaaab", RegexStepLimits.Default)).IsEqualTo(RegexMatchResult.NoMatch);
    }
}
