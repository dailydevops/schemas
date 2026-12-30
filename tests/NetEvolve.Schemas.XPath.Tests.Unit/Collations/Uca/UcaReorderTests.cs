#pragma warning disable CA1054 // Collation URIs are strings of the specification, not System.Uri.
namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary><c>reorder</c> of the Unicode collation URI: script groups move before the others (UTS #35, Part 5).</summary>
public class UcaReorderTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA?strength=primary;";

    [Test]
    // The default order is DUCET: Latin, Greek, Cyrillic, Georgian, Armenian, Hebrew, Arabic.
    [Arguments("", "a", "\u03B1", -1)]
    [Arguments("", "\u03B1", "\u0430", -1)]
    [Arguments("", "\u0430", "\u10D0", -1)]
    // A listed script moves before every script that is not listed.
    [Arguments("reorder=grek", "\u03B1", "a", -1)]
    [Arguments("reorder=cyrl", "\u0430", "\u03B1", -1)]
    [Arguments("reorder=cyrl", "\u0430", "a", -1)]
    // The listed scripts keep the order of the list.
    [Arguments("reorder=cyrl,grek,latn", "\u0430", "\u03B1", -1)]
    [Arguments("reorder=cyrl,grek,latn", "\u03B1", "a", -1)]
    [Arguments("reorder=latn,grek", "a", "\u03B1", -1)]
    [Arguments("reorder=grek,latn", "\u03B1", "a", -1)]
    // The code is case-insensitive.
    [Arguments("reorder=GREK", "\u03B1", "a", -1)]
    // Within a script the order stays.
    [Arguments("reorder=grek", "a", "b", -1)]
    [Arguments("reorder=grek", "\u03B1", "\u03B2", -1)]
    // Spaces, punctuation, symbols and digits stay before every script.
    [Arguments("reorder=grek", "1", "\u03B1", -1)]
    [Arguments("reorder=grek", "_", "\u03B1", -1)]
    // A script that is not listed and has no group here (Han, by its implicit weights) sorts after the listed ones.
    [Arguments("reorder=latn", "z", "\u4E00", -1)]
    [Arguments("reorder=hebr", "\u05D0", "a", -1)]
    [Arguments("reorder=arab", "\u0627", "a", -1)]
    [Arguments("reorder=geor", "\u10D0", "\u0430", -1)]
    [Arguments("reorder=armn", "\u0561", "a", -1)]
    // Equal strings stay equal.
    [Arguments("reorder=grek", "\u03B1", "\u0391", 0)]
    public async Task Compare_Reorder_OrdersTheScripts(string parameters, string first, string second, int expected)
    {
        var found = UcaCollationFactory.TryCreate(Base + parameters, out var collation);

        await Assert.That(found).IsTrue();
        await Assert.That(Math.Sign(collation!.Compare(first, second))).IsEqualTo(expected);
        await Assert.That(Math.Sign(collation.Compare(second, first))).IsEqualTo(-expected);
        if (expected == 0)
        {
            await Assert.That(collation.GetHashCode(first)).IsEqualTo(collation.GetHashCode(second));
        }
    }

    [Test]
    public async Task Compare_ReorderAtTertiaryStrength_KeepsTheLowerLevels()
    {
        _ = UcaCollationFactory.TryCreate("http://www.w3.org/2013/collation/UCA?reorder=grek", out var collation);

        await Assert.That(collation!.Compare("\u03B1", "a")).IsLessThan(0);
        await Assert.That(collation.Compare("a", "A")).IsLessThan(0);
        await Assert.That(collation.Compare("\u03B1", "\u0391")).IsLessThan(0);
    }

    [Test]
    public async Task TryGetCollationKey_Reorder_KeyOrderMatchesCompare()
    {
        _ = UcaCollationFactory.TryCreate(Base + "reorder=cyrl,grek", out var collation);

        await Assert.That(collation!.TryGetCollationKey("\u0430", out var cyrillic)).IsTrue();
        await Assert.That(collation.TryGetCollationKey("\u03B1", out var greek)).IsTrue();
        await Assert.That(collation.TryGetCollationKey("a", out var latin)).IsTrue();

        await Assert.That(cyrillic.AsSpan().SequenceCompareTo(greek.AsSpan())).IsLessThan(0);
        await Assert.That(greek.AsSpan().SequenceCompareTo(latin.AsSpan())).IsLessThan(0);
    }

    [Test]
    public async Task Substring_Reorder_MatchesOnTheReorderedWeights()
    {
        _ = UcaCollationFactory.TryCreate(Base + "reorder=grek", out var collation);

        await Assert
            .That(collation!.TryFind("a\u03B1b".AsSpan(), "\u0391".AsSpan(), out var index, out var length))
            .IsTrue();
        await Assert.That(index).IsEqualTo(1);
        await Assert.That(length).IsEqualTo(1);
    }

    [Test]
    [Arguments("reorder=latn,latn")]
    [Arguments("reorder=")]
    [Arguments("reorder=latn,")]
    [Arguments("reorder=,latn")]
    [Arguments("reorder=latin")]
    [Arguments("reorder=hani")]
    [Arguments("reorder=zzzz")]
    [Arguments("reorder=others")]
    [Arguments("reorder=space")]
    [Arguments("reorder=digit")]
    [Arguments("reorder=grek;reorder=latn")]
    [Arguments("reorder=la\u0074n\u0000")]
    public async Task TryCreate_UnsupportedReorder_IsFalse(string parameters)
    {
        await Assert.That(UcaCollationFactory.TryCreate(Base + parameters, out var collation)).IsFalse();
        await Assert.That(collation).IsNull();
    }

    [Test]
    public async Task TryCreate_ReorderWithFallbackNo_IsSupported()
    {
        await Assert.That(UcaCollationFactory.TryCreate(Base + "reorder=grek;fallback=no", out _)).IsTrue();
    }

    [Test]
    public async Task TryCreate_SameReorderInAnotherCase_IsAnotherUriButTheSameOrder()
    {
        _ = UcaCollationFactory.TryCreate(Base + "reorder=grek", out var lower);
        _ = UcaCollationFactory.TryCreate(Base + "reorder=GREK", out var upper);

        await Assert.That(lower!.Compare("\u03B1", "a")).IsEqualTo(upper!.Compare("\u03B1", "a"));
    }
}
