namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>The automaton maps code points to character classes, so input outside ASCII stays on it.</summary>
public class RegexProgramDfaAlphabetTests
{
    private static readonly RegexSyntax Syntax = new(RegexDialect.Xsd, NameEdition.Xml10FifthEdition);

    private static RegexProgram Compile(string pattern)
    {
        var parsed = RegexParser.Parse(pattern.AsSpan(), Syntax);
        _ = RegexProgram.TryCompile(parsed.Tree!, out var program);
        return program!;
    }

    [Test]
    [Arguments("\\p{L}+", "Jürgen")]
    [Arguments("\\p{L}+", "\U00010400\U00010401")]
    [Arguments("[äöü]+x", "äöüx")]
    [Arguments("\\S+@\\S+\\.\\S+", "jörg@bücher.example")]
    public async Task Match_NonAsciiInput_BuildsTransitionsOnTheAutomaton(string pattern, string input)
    {
        var program = Compile(pattern);

        var result = program.Match(input.AsSpan(), RegexStepLimits.Default);

        await Assert.That(result).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.DfaStateCount).IsGreaterThan(1);
    }

    [Test]
    public async Task Match_NonAsciiInput_KeepsTheTransitionTableAtTheClassCount()
    {
        // Two classes: letters and everything else; a state does not hold a row of 128 slots for them.
        var program = Compile("\\p{L}+");

        _ = program.Match("aä\U00010400".AsSpan(), RegexStepLimits.Default);

        await Assert.That(program.DfaClassCount).IsLessThanOrEqualTo(3);
    }

    [Test]
    public async Task Match_MoreThan255Classes_StaysCorrectAndAnswersAsciiOnTheAutomaton()
    {
        var pattern = string.Join('|', Enumerable.Range(0x400, 300).Select(c => ((char)c).ToString()));
        var program = Compile($"({pattern})+a");
        var limits = RegexStepLimits.Default;

        await Assert.That(program.Match("ЀԀa".AsSpan(), limits)).IsEqualTo(RegexMatchResult.Match);
        await Assert.That(program.Match("Ѐ؀a".AsSpan(), limits)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match("a".AsSpan(), limits)).IsEqualTo(RegexMatchResult.NoMatch);
        await Assert.That(program.Match("Ѐb".AsSpan(), limits)).IsEqualTo(RegexMatchResult.NoMatch);
    }

    [Test]
    [Arguments("\\p{L}+")]
    [Arguments("[^a]+")]
    [Arguments(".+")]
    [Arguments("\\w+-\\d{2}")]
    [Arguments("[ä-ü]+|\\p{Lu}x")]
    [Arguments("(\\P{L}|a)*\U00010400?")]
    public async Task Match_RandomMixedInput_GivesTheResultOfTheSimulation(string pattern)
    {
        var program = Compile(pattern);
        var limits = RegexStepLimits.Default;
        string[] pieces =
        [
            "a",
            "Z",
            "7",
            "-",
            "x",
            "\n",
            "ä",
            "Ü",
            "ß",
            "Ж",
            "\U00010400",
            "\U0001F600",
            "\ud800",
            "\udc00",
        ];
        var random = new Random(4711);

        for (var round = 0; round < 300; round++)
        {
            var length = random.Next(0, 9);
            var input = string.Concat(Enumerable.Range(0, length).Select(_ => pieces[random.Next(pieces.Length)]));

            await Assert
                .That(program.Match(input.AsSpan(), limits))
                .IsEqualTo(program.Match(input.AsSpan(), limits, out _));
        }
    }
}
