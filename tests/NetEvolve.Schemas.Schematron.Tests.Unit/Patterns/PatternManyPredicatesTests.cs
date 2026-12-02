namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System;
using System.Linq;
using System.Threading;
using static PatternFixture;

public class PatternManyPredicatesTests
{
    private const int SmallStack = 256 * 1024;

    // The scratch space of a positional step must not live on the stack when a step has very many predicates (#1916): 100,000
    // predicates need 800 KB per array, which a thread with a 256 KB stack cannot hold.
    [Test]
    [Arguments(8)]
    [Arguments(65)]
    [Arguments(100_000)]
    public async Task Matches_StepWithManyPositionalPredicates_DoesNotExhaustTheStack(int count)
    {
        var pattern = "a" + string.Concat(Enumerable.Repeat("[1]", count));

        var keys = OnSmallStack(() => MatchingKeys(pattern));

        await Assert.That(keys).IsEqualTo(MatchingKeys("a[1]"));
    }

    [Test]
    [Arguments(63)]
    [Arguments(64)]
    [Arguments(65)]
    public async Task Matches_StepWithPredicatesUsingLast_SizesAreTrackedAcrossTheThreshold(int count)
    {
        var pattern = "a" + string.Concat(Enumerable.Repeat("[last() > 0]", count - 1)) + "[last() > 1]";

        await Assert.That(MatchingKeys(pattern)).IsEqualTo(MatchingKeys("a[last() > 1]"));
    }

    private static string OnSmallStack(Func<string> action)
    {
        string? result = null;
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            SmallStack
        );
        thread.Start();
        thread.Join();

        return failure is null ? result! : throw new InvalidOperationException("The match failed.", failure);
    }
}
