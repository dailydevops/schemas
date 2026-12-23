namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings.StringsHarness;

/// <summary>
/// <c>fn:translate</c> with a long map string: the time is linear in the length of the argument plus the length of the map, and the
/// result is the same as for a short one (the first occurrence wins, a missing counterpart removes, positions count code points).
/// </summary>
public class TranslateLongMapTests
{
    // Sixty-five distinct code points that never occur in the arguments below: a map string above the length of the lookup threshold.
    private const string Filler = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ!#$%&()*+,-./:;<=>?@[]^_`{|}~";

    [Test]
    public async Task Translate_ALongMapAndALongArgument_IsLinear(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = new string('a', 300_000);
        var map = new string('b', 300_000) + "\U0001F600";

        var watch = Stopwatch.StartNew();
        var result = Text("translate", Str(source), Str(map), Str(string.Empty));
        watch.Stop();

        await Assert.That(result).IsEqualTo(source);
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }

    [Test]
    [Arguments("abca", "a", "A", "AbcA")]
    [Arguments("aaa", "aa", "bc", "bbb")] // the first occurrence in the map string wins
    [Arguments("abc", "b", "", "ac")] // no counterpart: removed
    [Arguments("a\U0001F600b", "\U0001F600", "x", "axb")]
    [Arguments("a\U0001F600b", "a", "\U0001F600", "\U0001F600\U0001F600b")]
    [Arguments("\U0001F600\U0001F601", "\U0001F601\U0001F600", "AB", "BA")]
    [Arguments("a\U0001F600b", "\U0001F600", "", "ab")]
    [Arguments("x\uD800y", "y", "z", "x\uD800z")] // a lone surrogate is never in the map
    public async Task Translate_ALongMap_GivesTheResultOfAShortOne(
        string source,
        string map,
        string translation,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text("translate", Str(source), Str(map + Filler), Str(translation))).IsEqualTo(expected);
    }

    [Test]
    public async Task Translate_ALongMapThatChangesNothing_ReturnsTheArgument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text("translate", Str("xyz"), Str(Filler), Str(Filler))).IsEqualTo("xyz");
    }
}
