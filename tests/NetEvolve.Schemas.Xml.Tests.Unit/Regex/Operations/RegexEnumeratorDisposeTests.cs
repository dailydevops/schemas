namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Operations;

using System.Buffers;
using NetEvolve.Schemas.Xml.Regex.Operations;

/// <summary>Disposing an enumerator and its copy, which is what a <see langword="using"/> declaration with a <see langword="foreach"/> does, is safe.</summary>
public class RegexEnumeratorDisposeTests
{
    private static int Count(RegexMatchEnumerator matches)
    {
        var count = 0;
        foreach (var match in matches)
        {
            count += match.Length;
        }

        return count;
    }

    // The foreach loop disposes its copy, the using declaration the original.
    private static void ForeachUnderUsing(RegexOperations operations, string input)
    {
        using var matches = operations.EnumerateMatches(input);
        foreach (var match in matches)
        {
            _ = match.Length;
        }
    }

    private static void TokensUnderUsing(RegexOperations operations, string input)
    {
        _ = operations.TryTokenize(input, null, out var tokens);
        using var enumerator = tokens;
        foreach (var token in enumerator)
        {
            _ = token.Length;
        }
    }

    // Two renters must not receive the same array, which a double return would allow.
    private static bool RentersShareAnArray(int width)
    {
        var first = ArrayPool<int>.Shared.Rent(width);
        var second = ArrayPool<int>.Shared.Rent(width);
        var shared = ReferenceEquals(first, second);
        ArrayPool<int>.Shared.Return(first);
        if (!shared)
        {
            ArrayPool<int>.Shared.Return(second);
        }

        return shared;
    }

    [Test]
    public async Task Foreach_UnderUsing_DoesNotReturnAnArrayTwice()
    {
        var operations = RegexOps.Create("(a)(b)?");

        ForeachUnderUsing(operations, "abaab");

        await Assert.That(RentersShareAnArray(6)).IsFalse();
    }

    [Test]
    public async Task Tokens_UnderUsing_DoNotReturnAnArrayTwice()
    {
        var operations = RegexOps.Create(",");

        TokensUnderUsing(operations, "a,b,c");

        await Assert.That(RentersShareAnArray(2)).IsFalse();
    }

    [Test]
    public async Task Dispose_CalledTwice_KeepsTheEnumerationEmpty()
    {
        var operations = RegexOps.Create("a");
        var matches = operations.EnumerateMatches("aa");

        matches.Dispose();
        matches.Dispose();

        await Assert.That(matches.MoveNext()).IsFalse();
        await Assert.That(Count(operations.EnumerateMatches("aa"))).IsEqualTo(2);
    }
}
