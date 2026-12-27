namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// <c>normalization=yes</c> (Functions and Operators 3.1, 5.3.4; UTS #10, 4.2): the strings are put in canonical decomposition before the
/// collation elements are read, so equivalent sequences compare equal on every level, with the embedded table instead of
/// <c>string.Normalize</c>.
/// </summary>
public class UcaNormalizationTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA";

    private static UcaCollation Create(UcaStrength strength, bool normalization, bool caseLevel = false) =>
        new(Base, DucetTable.Shared, strength, caseLevel, UcaCaseFirst.Off, normalization);

    [Test]
    // Combining marks not in canonical order differ on the secondary level without normalization.
    [Arguments("a\u0301\u0323", "a\u0323\u0301")]
    // Hangul jamo against the precomposed syllable: the syllable has no entry of its own.
    [Arguments("\uAC01", "\u1100\u1161\u11A8")]
    [Arguments("\uAC00", "\u1100\u1161")]
    // A singleton decomposition and a decomposition that decomposes again.
    [Arguments("\u212B", "A\u030A")]
    [Arguments("\u0344", "\u0308\u0301")]
    [Arguments("\u1E9B\u0323", "\u017F\u0323\u0307")]
    public async Task Compare_EquivalentSequences_AreEqualAtEveryStrength(string left, string right)
    {
        foreach (
            var strength in new[]
            {
                UcaStrength.Primary,
                UcaStrength.Secondary,
                UcaStrength.Tertiary,
                UcaStrength.Identical,
            }
        )
        {
            var collation = Create(strength, normalization: true);

            await Assert.That(collation.Compare(left, right)).IsEqualTo(0);
            await Assert.That(collation.Compare(right, left)).IsEqualTo(0);
            await Assert.That(collation.GetHashCode(left)).IsEqualTo(collation.GetHashCode(right));
        }
    }

    [Test]
    public async Task Compare_MarksOutOfCanonicalOrderWithoutNormalization_DifferOnTheSecondaryLevel()
    {
        var collation = Create(UcaStrength.Tertiary, normalization: false);

        await Assert.That(collation.Compare("a\u0301\u0323", "a\u0323\u0301")).IsNotEqualTo(0);
    }

    [Test]
    public async Task Compare_HangulSyllableWithoutNormalization_DiffersFromItsJamo()
    {
        var collation = Create(UcaStrength.Primary, normalization: false);

        await Assert.That(collation.Compare("\uAC01", "\u1100\u1161\u11A8")).IsNotEqualTo(0);
    }

    [Test]
    public async Task Compare_NormalizationKeepsTheOrderOfDifferentStrings()
    {
        var collation = Create(UcaStrength.Tertiary, normalization: true);

        await Assert.That(collation.Compare("e\u0301", "f")).IsLessThan(0);
        await Assert.That(collation.Compare("e", "e\u0301")).IsLessThan(0);
        await Assert.That(collation.Compare("a", "A")).IsLessThan(0);
        await Assert.That(collation.Compare("\uAC01", "\uAC02")).IsLessThan(0);
    }

    [Test]
    public async Task Compare_NormalizationWithCaseLevel_ComparesTheDecomposedForm()
    {
        var collation = Create(UcaStrength.Tertiary, normalization: true, caseLevel: true);

        await Assert.That(collation.Compare("\u00C5", "A\u030A")).IsEqualTo(0);
        await Assert.That(collation.Compare("\u00E5", "A\u030A")).IsLessThan(0);
    }

    [Test]
    public async Task Compare_AsciiStrings_AreUnchangedByNormalization()
    {
        var plain = Create(UcaStrength.Tertiary, normalization: false);
        var normalized = Create(UcaStrength.Tertiary, normalization: true);

        await Assert.That(normalized.Compare("abc", "abd")).IsEqualTo(plain.Compare("abc", "abd"));
        await Assert.That(normalized.GetHashCode("abc")).IsEqualTo(plain.GetHashCode("abc"));
    }

    [Test]
    [Arguments(Base + "?normalization=yes")]
    [Arguments(Base + "?strength=primary;normalization=yes")]
    [Arguments(Base + "?strength=identical;normalization=yes")]
    [Arguments(Base + "?normalization=yes;caseLevel=yes;caseFirst=upper")]
    public async Task Factory_NormalizationYes_ResolvesToANormalizingCollation(string collationName)
    {
        await Assert.That(UcaCollationFactory.TryCreate(collationName, out var collation)).IsTrue();
        await Assert.That(collation!.Compare("\uAC01", "\u1100\u1161\u11A8")).IsEqualTo(0);
        await Assert.That(collation.Compare("a\u0301\u0323", "a\u0323\u0301")).IsEqualTo(0);
    }

    [Test]
    [Arguments(Base + "?normalization=no")]
    [Arguments(Base + "?strength=primary;normalization=no")]
    public async Task Factory_NormalizationNo_DoesNotNormalize(string collationName)
    {
        await Assert.That(UcaCollationFactory.TryCreate(collationName, out var collation)).IsTrue();
        await Assert.That(collation!.Compare("\uAC01", "\u1100\u1161\u11A8")).IsNotEqualTo(0);
    }

    [Test]
    [Arguments(Base + "?normalization=maybe")]
    [Arguments(Base + "?normalization=yes;normalization=yes")]
    [Arguments(Base + "?normalization=yes;alternate=shifted")]
    public async Task Factory_NormalizationWithAnUnhonoredValue_IsRefused(string collationName)
    {
        await Assert.That(UcaCollationFactory.TryCreate(collationName, out var collation)).IsFalse();
        await Assert.That(collation).IsNull();
    }
}
