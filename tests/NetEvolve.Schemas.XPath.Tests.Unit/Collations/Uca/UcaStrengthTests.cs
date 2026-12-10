namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The Unicode collation at secondary and tertiary strength (UTS #10, Functions and Operators 3.1, 5.3.3): accents count from the secondary
/// level, case from the tertiary level, a level is compared only when every level before it is equal, and nothing here allocates.
/// </summary>
public class UcaStrengthTests
{
    private const string Uri = "http://www.w3.org/2013/collation/UCA";
    private const int Warmups = 50;

    private static readonly UcaCollation Secondary = new(
        Uri + "?strength=secondary",
        DucetTable.Shared,
        UcaStrength.Secondary
    );
    private static readonly UcaCollation Tertiary = new(Uri, DucetTable.Shared, UcaStrength.Tertiary);

    [Test]
    [Arguments("a", "A", 0)]
    [Arguments("a", "á", -1)]
    [Arguments("é", "e", 1)]
    [Arguments("e", "f", -1)]
    [Arguments("É", "é", 0)]
    [Arguments("cote", "coté", -1)]
    [Arguments("coté", "côte", -1)]
    [Arguments("côte", "côté", -1)]
    [Arguments("Ab", "aB", 0)]
    [Arguments("", "́", -1)]
    public async Task Secondary_CountsAccentsButNotCase(string first, string second, int sign)
    {
        await Assert.That(Math.Sign(Secondary.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(Secondary.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(Secondary.AreEqual(first, second)).IsEqualTo(sign == 0);
    }

    [Test]
    [Arguments("a", "A", -1)]
    [Arguments("A", "á", -1)]
    [Arguments("ab", "aB", -1)]
    [Arguments("aB", "Ab", -1)]
    [Arguments("a", "a", 0)]
    [Arguments("é", "é", 0)]
    [Arguments("É", "É", 0)]
    [Arguments("a\0b", "ab", 0)]
    [Arguments("Ä", "ä", 1)]
    [Arguments("α", "Α", -1)]
    [Arguments("привет", "Привет", -1)]
    [Arguments("a", "", 1)]
    [Arguments("", "", 0)]
    public async Task Tertiary_CountsCaseAfterAccents(string first, string second, int sign)
    {
        await Assert.That(Math.Sign(Tertiary.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(Tertiary.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(Tertiary.AreEqual(first, second)).IsEqualTo(sign == 0);
    }

    [Test]
    public async Task Levels_PrimaryDecidesBeforeSecondaryBeforeTertiary()
    {
        await Assert.That(Tertiary.Compare("Z", "a")).IsGreaterThan(0);
        await Assert.That(Tertiary.Compare("á", "b")).IsLessThan(0);
        await Assert.That(Secondary.Compare("Z", "á")).IsGreaterThan(0);
    }

    [Test]
    public async Task Tertiary_ExpandingLetterDiffersFromItsSpelledOutSequence()
    {
        // allkeys.txt gives U+00E6 the elements [a][secondary-only mark][e], so it sorts after "ae" at the secondary level and on.
        await Assert.That(Secondary.Compare("æ", "ae")).IsGreaterThan(0);
        await Assert.That(Tertiary.Compare("æ", "af")).IsLessThan(0);
    }

    [Test]
    public async Task ImplicitWeights_AreOrderedAndEqualAtEveryLevel()
    {
        await Assert.That(Tertiary.Compare("͸", "͹")).IsLessThan(0);
        await Assert.That(Tertiary.Compare("͸", "͸")).IsEqualTo(0);
        await Assert.That(Secondary.Compare("\U0010FFFD", "\U0010FFFE")).IsLessThan(0);
    }

    [Test]
    [Arguments("a", "a")]
    [Arguments("é", "é")]
    [Arguments("ΩΜΕΓΑ", "ΩΜΕΓΑ")]
    public async Task GetHashCode_Tertiary_IsTheSameForEqualStrings(string first, string second)
    {
        await Assert.That(Tertiary.AreEqual(first, second)).IsTrue();
        await Assert.That(Tertiary.GetHashCode(first)).IsEqualTo(Tertiary.GetHashCode(second));
    }

    [Test]
    [Arguments("a", "A")]
    [Arguments("É", "é")]
    public async Task GetHashCode_Secondary_IsTheSameForEqualStrings(string first, string second)
    {
        await Assert.That(Secondary.AreEqual(first, second)).IsTrue();
        await Assert.That(Secondary.GetHashCode(first)).IsEqualTo(Secondary.GetHashCode(second));
    }

    [Test]
    public async Task GetHashCode_Tertiary_DiffersForTheCommonUnequalStrings()
    {
        await Assert.That(Tertiary.GetHashCode("a")).IsNotEqualTo(Tertiary.GetHashCode("A"));
        await Assert.That(Tertiary.GetHashCode("a")).IsNotEqualTo(Tertiary.GetHashCode("á"));
    }

    [Test]
    public async Task Constructor_UnknownStrength_IsArgumentOutOfRangeException() =>
        await Assert
            .That(() => new UcaCollation(Uri, DucetTable.Shared, (UcaStrength)9))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public void Operations_DoNotAllocate()
    {
        const string first = "Résumé Ωμέγα Привет";
        const string second = "RESUME ωμεγα привет";

        AllocationAssert.NoAllocation(() => _ = Tertiary.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Secondary.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Tertiary.AreEqual(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Tertiary.GetHashCode(first), warmups: Warmups);
    }
}
