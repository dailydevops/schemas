namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Operations;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Operations;

/// <summary>The step ceiling applies to a whole enumeration, replacement or tokenization, not to each search.</summary>
public class RegexStepBudgetTests
{
    private const int Length = 300;

    // The first alternative scans to the end of the input before the second one matches a single digit: one search costs about
    // three steps per remaining character, far below the ceiling, while all the searches together exceed it.
    private const string Nfa = @"\d+\.|\d";
    private const string Captures = @"(\d+\.)|\d";
    private const string BackReference = @"(7+)x\1|7";

    private static readonly RegexStepLimits Limits = RegexStepLimits
        .Default.WithMaxNfaSteps(2_000)
        .WithMaxBacktrackSteps(2_000);

    // A backtracking search costs more steps per character, so a shorter input keeps a single search below the ceiling.
    private static int LengthOf(string pattern) => pattern == BackReference ? 60 : Length;

    private static string Digits(string pattern) => RegexOps.Repeat("7", LengthOf(pattern));

    [Test]
    [Arguments(Nfa)]
    [Arguments(Captures)]
    [Arguments(BackReference)]
    public async Task EnumerateMatches_ManySearchesAboveTheCeiling_IsAborted(
        string pattern,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operations = RegexOps.Create(pattern);
        var count = 0;

        var matches = operations.EnumerateMatches(Digits(pattern), Limits);
        while (matches.MoveNext())
        {
            count++;
        }

        var aborted = matches.IsAborted;
        matches.Dispose();

        await Assert.That(aborted).IsTrue();
        await Assert.That(count).IsLessThan(LengthOf(pattern));
    }

    [Test]
    [Arguments(Nfa)]
    [Arguments(Captures)]
    [Arguments(BackReference)]
    public async Task EnumerateMatches_UnderTheDefaultCeiling_FindsEveryMatch(
        string pattern,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operations = RegexOps.Create(pattern);
        var count = 0;

        var matches = operations.EnumerateMatches(Digits(pattern));
        while (matches.MoveNext())
        {
            count++;
        }

        var aborted = matches.IsAborted;
        matches.Dispose();

        await Assert.That(aborted).IsFalse();
        await Assert.That(count).IsEqualTo(LengthOf(pattern));
    }

    [Test]
    [Arguments(Nfa)]
    [Arguments(BackReference)]
    public async Task Replace_ManySearchesAboveTheCeiling_IsAborted(string pattern, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operations = RegexOps.Create(pattern);

        var status = operations.Replace(Digits(pattern), "x", Limits, out var result);

        await Assert.That(status).IsEqualTo(RegexOperationStatus.Aborted);
        await Assert.That(result).IsNull();
    }

    [Test]
    [Arguments(Nfa)]
    [Arguments(BackReference)]
    public async Task TryTokenize_ManySearchesAboveTheCeiling_IsAborted(
        string pattern,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operations = RegexOps.Create(pattern);

        var status = operations.TryTokenize(Digits(pattern), Limits, out var tokens);
        while (tokens.MoveNext()) { }

        var aborted = tokens.IsAborted;
        tokens.Dispose();

        await Assert.That(status).IsEqualTo(RegexOperationStatus.Success);
        await Assert.That(aborted).IsTrue();
    }
}
