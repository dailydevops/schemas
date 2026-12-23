namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes;

using System;
using System.Linq;
using System.Reflection;
using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;

public class DtdTokenSetTests
{
    [Test]
    public async Task Create_WithNull_Throws() =>
        await Assert.That(() => DtdTokenSet.Create(null!)).Throws<ArgumentNullException>();

    [Test]
    public async Task Contains_EmptySet_ReportsNothing()
    {
        var set = DtdTokenSet.Create([]);

        await Assert.That(set.Contains("a".AsSpan())).IsFalse();
        await Assert.That(set.Contains(ReadOnlySpan<char>.Empty)).IsFalse();
    }

    [Test]
    public async Task Contains_DuplicatesAndManyTokens_MatchesOrdinallyAndExactly()
    {
        var tokens = Enumerable.Range(0, 5_000).Select(i => "t" + i).Concat(["t1", "t2", "Yes"]).ToArray();
        var set = DtdTokenSet.Create(tokens);

        await Assert.That(tokens.All(t => set.Contains(t.AsSpan()))).IsTrue();
        await Assert.That(set.Contains("yes".AsSpan())).IsFalse();
        await Assert.That(set.Contains("t5000".AsSpan())).IsFalse();
        await Assert.That(set.Contains("t".AsSpan())).IsFalse();
        await Assert.That(Enumerable.Range(5_000, 5_000).Any(i => set.Contains(("t" + i).AsSpan()))).IsFalse();
    }

    // A lookup by hash stops at the first empty slot of its probe chain; a scan of the table would find the moved token.
    [Test]
    public async Task Contains_TokenOutsideItsProbeChain_IsNotFoundByScanningTheTable()
    {
        var set = DtdTokenSet.Create(["a"]);
        var field = typeof(DtdTokenSet).GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var slots = (string?[])field.GetValue(set)!;
        var home = Array.IndexOf(slots, "a");

        slots[home] = null;
        slots[(home + 1) % slots.Length] = "a";

        await Assert.That(set.Contains("a".AsSpan())).IsFalse();
    }
}
