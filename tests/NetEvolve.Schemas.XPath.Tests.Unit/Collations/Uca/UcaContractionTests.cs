namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The contractions of the DUCET (UTS #10, 3.3 and S2.1): a sequence that has an entry of its own gets its elements, also when marks sit between
/// its code points and the marks are not blocked from it, and the substring operations never split it.
/// </summary>
public class UcaContractionTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA";

    private static UcaCollation Collation(string parameters = "")
    {
        _ = UcaCollationFactory.TryCreate(Base + parameters, out var collation);
        return collation!;
    }

    [Test]
    // U+0438 U+0306 is the contraction of U+0439.
    [Arguments("\u0438\u0306", "\u0439")]
    // Contractions of three code points: the Kannada vowel sign OO and the Sinhala vowel sign kombuva haa diga aela-pilla.
    [Arguments("\u0CC6\u0CC2\u0CD5", "\u0CCA\u0CD5")]
    [Arguments("\u0DD9\u0DCF\u0DCA", "\u0DDC\u0DCA")]
    public async Task Compare_Contraction_IsEqualToItsElementsAtEveryStrength(string left, string right)
    {
        foreach (var parameters in new[] { "?strength=primary", "?strength=secondary" })
        {
            await Assert.That(Collation(parameters).Compare(left, right)).IsEqualTo(0);
        }

        await Assert.That(Collation().Compare(left, right)).IsEqualTo(0);
        await Assert.That(Collation().GetHashCode(left)).IsEqualTo(Collation().GetHashCode(right));
    }

    [Test]
    public async Task Compare_ContractionOfSupplementaryCodePoints_IsReadAsOne()
    {
        // Gurung khema vowel sign O (three code points) sorts after vowel sign E (two), which sorts after U (two).
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\U0001611E\U0001611E\U0001611F", "\U0001611E\U0001611F")).IsGreaterThan(0);
        await Assert
            .That(collation.Compare("\U0001611E\U0001611E\U0001611F", "\U0001611E\U0001611E\U00016120"))
            .IsLessThan(0);
    }

    [Test]
    public async Task Compare_ThaiPrevowelAndConsonant_SortByTheConsonant()
    {
        // SARA E + KO KAI is the contraction [KO KAI][SARA E]: the consonant decides first.
        await Assert.That(Collation().Compare("\u0E40\u0E01", "\u0E02\u0E01")).IsLessThan(0);
        await Assert.That(Collation().Compare("\u0E40\u0E02", "\u0E01\u0E01")).IsGreaterThan(0);
        await Assert.That(Collation("?strength=primary").Compare("\u0E40\u0E01", "\u0E01\u0E40")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_MarkBetweenTheCodePointsOfAContraction_IsDiscontiguous()
    {
        // U+0438 U+0323 U+0306: the dot below (class 220) does not block the breve (class 230), so the letter is U+0439 with the dot below.
        var collation = Collation();

        await Assert.That(collation.Compare("\u0438\u0323\u0306", "\u0439\u0323")).IsEqualTo(0);
        await Assert.That(collation.Compare("\u0438\u0323\u0306", "\u0439")).IsGreaterThan(0);
        await Assert.That(collation.Compare("\u0438\u0323\u0306", "\u0438\u0323")).IsGreaterThan(0);
        await Assert.That(collation.GetHashCode("\u0438\u0323\u0306")).IsEqualTo(collation.GetHashCode("\u0439\u0323"));
    }

    [Test]
    public async Task Compare_MarkOfTheSameClassBetweenTheCodePoints_BlocksTheContraction()
    {
        // The acute accent (class 230) blocks the breve (class 230): no contraction.
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\u0438\u0301\u0306", "\u0439")).IsLessThan(0);
        await Assert.That(collation.Compare("\u0438\u0301\u0306", "\u0438")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_StarterBetweenTheCodePoints_BlocksTheContraction() =>
        await Assert.That(Collation("?strength=primary").Compare("\u0438a\u0306", "\u0439")).IsLessThan(0);

    [Test]
    public async Task Compare_MarkOfALowerClassBeforeTheBreve_DoesNotBlockIt()
    {
        // The Hebrew point sheva (class 10) is below the breve (class 230).
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\u0438\u05B0\u0306", "\u0439")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_MarkOfAHigherClassBeforeTheBreve_BlocksIt()
    {
        // The Greek ypogegrammeni (class 240) is above the breve (class 230): the breve stays a mark of the letter U+0438.
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\u0438\u0345\u0306", "\u0438")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_LongRunOfMarksAfterAStarter_IsReadInLinearTime()
    {
        var marks = new string('\u0301', 100_000);
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\u0438" + marks + "\u0306", "\u0438")).IsEqualTo(0);
        await Assert
            .That(
                collation.Compare("\u0438" + new string('\u0323', 10) + "\u0306", "\u0439" + new string('\u0323', 10))
            )
            .IsEqualTo(0);
        // A mark further than 64 UTF-16 units from the starter is never part of a contraction (the scan is bounded).
        await Assert.That(collation.Compare("\u0438" + new string('\u0323', 100) + "\u0306", "\u0438")).IsEqualTo(0);
        await Assert
            .That(collation.Compare("\u0438" + new string('\u0323', 100_000) + "\u0306", "\u0438"))
            .IsEqualTo(0);
    }

    [Test]
    public async Task Compare_ContractionWithNormalization_FollowsCanonicalOrder()
    {
        // Out of canonical order (breve before dot below) the normalization sorts the marks, and the contraction applies.
        var collation = Collation("?normalization=yes");

        await Assert.That(collation.Compare("\u0438\u0306\u0323", "\u0439\u0323")).IsEqualTo(0);
        await Assert.That(collation.Compare("\u0419", "\u0418\u0306")).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_ContractionAtTheEndOfTheText_IsNotReadBeyondIt()
    {
        var collation = Collation("?strength=primary");

        await Assert.That(collation.Compare("\u0438", "\u0438")).IsEqualTo(0);
        await Assert.That(collation.Compare("\u0E40", "\u0E40")).IsEqualTo(0);
        await Assert.That(collation.Compare("\u0E40", "\u0E40\u0E01")).IsGreaterThan(0);
    }

    [Test]
    public async Task TryGetCollationKey_ContractionAndItsElements_GiveEqualKeys()
    {
        var collation = Collation();

        _ = collation.TryGetCollationKey("\u0438\u0323\u0306", out var first);
        _ = collation.TryGetCollationKey("\u0439\u0323", out var second);

        await Assert.That(first).IsEquivalentTo(second);
    }

    [Test]
    [Arguments("?strength=primary", "x\u0E40\u0E01y", "\u0E40\u0E01", 1, 2)]
    [Arguments("?strength=primary", "\u0E40\u0E01y", "\u0E40", -1, 0)]
    [Arguments("?strength=primary", "\u0E40\u0E01y", "\u0E01", -1, 0)]
    [Arguments("?strength=primary", "a\u0438\u0306b", "\u0439", 1, 2)]
    [Arguments("", "a\u0438\u0323\u0306b", "\u0439\u0323", 1, 3)]
    public async Task TryFind_ContractionIsOneUnit(string parameters, string text, string value, int index, int length)
    {
        var found = Collation(parameters).TryFind(text, value, out var actualIndex, out var actualLength);

        await Assert.That((found, actualIndex, actualLength)).IsEqualTo((index >= 0, index, length));
    }

    [Test]
    public async Task StartsWithAndEndsWith_ContractionIsOneUnit()
    {
        var collation = Collation("?strength=primary");

        await Assert.That(collation.StartsWith("\u0E40\u0E01x", "\u0E40\u0E01")).IsTrue();
        await Assert.That(collation.EndsWith("x\u0E40\u0E01", "\u0E40\u0E01")).IsTrue();
        await Assert.That(collation.StartsWith("\u0E40\u0E01x", "\u0E40")).IsFalse();
        await Assert.That(collation.EndsWith("x\u0E40\u0E01", "\u0E01")).IsFalse();
    }
}
