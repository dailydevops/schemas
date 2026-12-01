namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Characterization of the cached automaton: many threads match the same program while the transition cache fills, and
/// every answer must equal the answer of the simulation.
/// </summary>
public class RegexProgramDfaConcurrencyTests
{
    private static RegexProgram Compile(string pattern)
    {
        var syntax = new RegexSyntax(RegexDialect.Xsd, NameEdition.Xml10FifthEdition, RegexOptions.None);
        var tree = RegexParser.Parse(pattern.AsSpan(), syntax).Tree!;
        _ = RegexProgram.TryCompile(tree, out var program);
        return program!;
    }

    [Test]
    public async Task Match_SharedProgramFromSeveralThreads_AnswersLikeTheSimulation(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var program = Compile("[a-z]+(-[0-9]{1,3}|[A-Z]*)x?");
        var inputs = new[] { "abc", "abc-12", "abc-1234", "abcDEF", "abcx", "ABC", "a-", "q-999x", "zz9", "" };
        var limits = RegexStepLimits.Default;
        var expected = new RegexMatchResult[inputs.Length];
        for (var i = 0; i < inputs.Length; i++)
        {
            expected[i] = program.Match(inputs[i].AsSpan(), limits, out _);
        }

        var shared = Compile("[a-z]+(-[0-9]{1,3}|[A-Z]*)x?");
        var mismatches = 0;
        var tasks = new Task[8];
        for (var t = 0; t < tasks.Length; t++)
        {
            tasks[t] = Task.Run(
                () =>
                {
                    for (var round = 0; round < 200; round++)
                    {
                        for (var i = 0; i < inputs.Length; i++)
                        {
                            if (shared.Match(inputs[i].AsSpan(), limits) != expected[i])
                            {
                                _ = Interlocked.Increment(ref mismatches);
                            }
                        }
                    }
                },
                cancellationToken
            );
        }

        await Task.WhenAll(tasks).WaitAsync(cancellationToken);
        await Assert.That(mismatches).IsEqualTo(0);
    }
}
