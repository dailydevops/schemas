namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations.Uca;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// The Unicode collation at primary strength (UTS #10, Functions and Operators 3.1, 5.3.3): case and accents do not count, scripts follow the
/// DUCET order, the order is total (implicit weights), and nothing here allocates.
/// </summary>
public class UcaCollationTests
{
    private const string Uri = "http://www.w3.org/2013/collation/UCA?strength=primary";
    private const int Warmups = 50;

    private static readonly UcaCollation Collation = new(Uri, DucetTable.Shared);

    [Test]
    public async Task Uri_IsTheOneItWasCreatedWith() => await Assert.That(Collation.Uri).IsEqualTo(Uri);

    [Test]
    [Arguments("a", "A", 0)]
    [Arguments("Hello", "hELLO", 0)]
    [Arguments("é", "e", 0)]
    [Arguments("É", "e", 0)]
    [Arguments("résumé", "RESUME", 0)]
    [Arguments("", "", 0)]
    [Arguments("a", "b", -1)]
    [Arguments("b", "A", 1)]
    [Arguments("abc", "ABCD", -1)]
    [Arguments("ABCD", "abc", 1)]
    [Arguments("a", "", 1)]
    [Arguments("", "a", -1)]
    public async Task Compare_Latin_IgnoresCaseAndAccents(string first, string second, int sign)
    {
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(Collation.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(Collation.AreEqual(first, second)).IsEqualTo(sign == 0);
    }

    [Test]
    [Arguments("α", "Α", 0)]
    [Arguments("ά", "α", 0)]
    [Arguments("αβγ", "ΑΒΓ", 0)]
    [Arguments("α", "β", -1)]
    [Arguments("ω", "ψ", 1)]
    [Arguments("Ω", "ω", 0)]
    [Arguments("αβ", "α", 1)]
    public async Task Compare_Greek_IgnoresCaseAndTonos(string first, string second, int sign) =>
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);

    [Test]
    [Arguments("а", "А", 0)]
    [Arguments("привет", "ПРИВЕТ", 0)]
    [Arguments("й", "и", 1)]
    [Arguments("а", "б", -1)]
    [Arguments("я", "ю", 1)]
    [Arguments("ё", "е", 0)]
    public async Task Compare_Cyrillic_IgnoresCaseAndMarks(string first, string second, int sign) =>
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);

    [Test]
    [Arguments("z", "α", -1)]
    [Arguments("Z", "α", -1)]
    [Arguments("ω", "а", -1)]
    [Arguments("я", "a", 1)]
    [Arguments("z", "а", -1)]
    public async Task Compare_Scripts_FollowTheDucetOrderLatinGreekCyrillic(string first, string second, int sign) =>
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);

    [Test]
    [Arguments("æ", "ae", 0)]
    [Arguments("æ", "af", -1)]
    [Arguments("æ", "a", 1)]
    [Arguments("æ", "ad", 1)]
    public async Task Compare_ExpandingLetter_IsItsSequenceOfPrimaryWeights(string first, string second, int sign) =>
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);

    [Test]
    public async Task Compare_IgnorableCharacters_AreSkipped()
    {
        await Assert.That(Collation.Compare("á", "a")).IsEqualTo(0);
        await Assert.That(Collation.Compare("́a", "a")).IsEqualTo(0);
        await Assert.That(Collation.Compare("á́b", "ab")).IsEqualTo(0);
        await Assert.That(Collation.Compare("́", string.Empty)).IsEqualTo(0);
        await Assert.That(Collation.Compare("a\0b", "ab")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_DecomposedSequenceOfAContraction_IsTheContractedLetter()
    {
        // allkeys.txt has the contraction U+0438 U+0306 equal to U+0439, so the sequence is the letter, without normalization.
        await Assert.That(Collation.Compare("\u0438\u0306", "\u0439")).IsEqualTo(0);
        await Assert.That(Collation.Compare("\u0438\u0306", "\u0438")).IsGreaterThan(0);
    }

    [Test]
    // The ranges that share a base weight continue one another (UTS #10, 10.1.3): the Tangut supplement follows the Tangut block.
    [Arguments(0x17000, 0x187FF)]
    [Arguments(0x187FF, 0x18D00)]
    [Arguments(0x18D00, 0x18D7F)]
    [Arguments(0x18800, 0x18D80)]
    [Arguments(0x18D80, 0x1B170)]
    public async Task Compare_RangesOfTheSameImplicitBase_ContinueOneAnother(int lower, int higher)
    {
        var table = DucetTable.Shared;
        table.GetImplicit(lower, out var lowerFirst, out var lowerSecond);
        table.GetImplicit(higher, out var higherFirst, out var higherSecond);

        await Assert.That((lowerFirst, lowerSecond)).IsNotEqualTo((higherFirst, higherSecond));
        await Assert.That(Collation.Compare(char.ConvertFromUtf32(lower), char.ConvertFromUtf32(higher))).IsLessThan(0);
    }

    [Test]
    public async Task Compare_PunctuationAndDigits_AreNonIgnorable()
    {
        await Assert.That(Collation.Compare("a b", "ab")).IsNotEqualTo(0);
        await Assert.That(Collation.Compare(" ", "a")).IsLessThan(0);
        await Assert.That(Collation.Compare("1", "a")).IsLessThan(0);
        await Assert.That(Collation.Compare("1", "2")).IsLessThan(0);
    }

    [Test]
    public async Task Compare_SupplementaryCharacters_UseTheirCodePointsNotTheirSurrogates()
    {
        // U+10400 DESERET CAPITAL LETTER LONG I and U+10428 DESERET SMALL LETTER LONG I share the primary weight.
        await Assert.That(Collation.Compare("\U00010400", "\U00010428")).IsEqualTo(0);
        await Assert.That(Collation.Compare("\U00010400", "\U00010401")).IsLessThan(0);
        await Assert.That(Collation.Compare("😀", "😀")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_Han_CoreBeforeExtensionBeforeUnassigned()
    {
        // U+9FFF (core), U+3400 (extension A), U+20000 (extension B), U+3347A (unassigned, after the last unified ideograph).
        await Assert.That(Collation.Compare("\u9FFF", "\u3400")).IsLessThan(0);
        await Assert.That(Collation.Compare("\u3400", "\U00020000")).IsLessThan(0);
        await Assert.That(Collation.Compare("\U00033479", "\U0003347A")).IsLessThan(0);
    }

    [Test]
    public async Task Compare_CodePointsWithoutEntry_FormATotalOrderThroughImplicitWeights()
    {
        await Assert.That(Collation.Compare("͸", "͹")).IsLessThan(0);
        await Assert.That(Collation.Compare("͹", "͸")).IsGreaterThan(0);
        await Assert.That(Collation.Compare("͸", "͸")).IsEqualTo(0);
        await Assert.That(Collation.Compare("я", "͸")).IsLessThan(0);
        await Assert.That(Collation.Compare("一", "丁")).IsLessThan(0);
        await Assert.That(Collation.Compare("я", "一")).IsLessThan(0);
        await Assert.That(Collation.Compare("\U00017000", "\U00017001")).IsLessThan(0);
        await Assert.That(Collation.Compare("\U0010FFFD", "\U0010FFFE")).IsLessThan(0);
        await Assert.That(Collation.Compare("一", "\U00020000")).IsLessThan(0);
    }

    [Test]
    public async Task Compare_UnpairedSurrogate_CountsAsItsOwnCodePoint()
    {
        await Assert.That(Collation.Compare("\uD800", "\uD800")).IsEqualTo(0);
        await Assert.That(Collation.Compare("\uD800", "\uD801")).IsLessThan(0);
        await Assert.That(Collation.Compare("\uDC00x", "\uDC00x")).IsEqualTo(0);
        await Assert.That(Collation.Compare("a\uD800", "a")).IsGreaterThan(0);
    }

    [Test]
    [Arguments("a", "A")]
    [Arguments("é", "e")]
    [Arguments("ΩΜΕΓΑ", "ωμεγα")]
    [Arguments("ПРИВЕТ", "привет")]
    [Arguments("æ", "ae")]
    [Arguments("", "́")]
    public async Task GetHashCode_IsTheSameForEqualStrings(string first, string second)
    {
        await Assert.That(Collation.AreEqual(first, second)).IsTrue();
        await Assert.That(Collation.GetHashCode(first)).IsEqualTo(Collation.GetHashCode(second));
    }

    [Test]
    public async Task GetHashCode_DiffersForTheCommonUnequalStrings()
    {
        await Assert.That(Collation.GetHashCode("a")).IsNotEqualTo(Collation.GetHashCode("b"));
        await Assert.That(Collation.GetHashCode("ab")).IsNotEqualTo(Collation.GetHashCode("ba"));
    }

    [Test]
    public async Task NullArguments_AreArgumentNullException()
    {
        await Assert.That(() => Collation.Compare(null!, "a")).Throws<ArgumentNullException>();
        await Assert.That(() => Collation.Compare("a", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => Collation.AreEqual(null!, "a")).Throws<ArgumentNullException>();
        await Assert.That(() => Collation.GetHashCode(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => new UcaCollation(Uri, null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public void Operations_DoNotAllocate()
    {
        const string first = "Résumé Ωμέγα Привет";
        const string second = "RESUME ωμεγα привет";

        AllocationAssert.NoAllocation(() => _ = Collation.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.AreEqual(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.GetHashCode(first), warmups: Warmups);
    }
}
