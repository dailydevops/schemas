namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The canonical decomposition (NFD, from the embedded table instead of <c>string.Normalize</c>) and the identical strength of the
/// Unicode collation (UTS #10, 8.1 and 8.2, the identical level; Functions and Operators 3.1, 5.3.4, <c>strength</c>): after all other
/// levels are equal, the strings compare by the code points of their NFD form.
/// </summary>
public class UcaIdenticalTests
{
    private const string Uri = "http://www.w3.org/2013/collation/UCA?strength=identical";

    private static UcaCollation Create(UcaStrength strength = UcaStrength.Identical, bool caseLevel = false) =>
        new(Uri, DucetTable.Shared, strength, caseLevel);

    [Test]
    [Arguments("", "")]
    [Arguments("abc", "abc")]
    [Arguments("é", "e\u0301")]
    [Arguments("\u212B", "A\u030A")]
    [Arguments("\u00C5", "A\u030A")]
    [Arguments("\u0344", "\u0308\u0301")]
    // The combining marks are put in canonical order (a lower combining class first).
    [Arguments("a\u0301\u0323", "a\u0323\u0301")]
    [Arguments("\u1E9B\u0323", "\u017F\u0323\u0307")]
    // Hangul syllables decompose algorithmically.
    [Arguments("\uAC01", "\u1100\u1161\u11A8")]
    [Arguments("\uAC00", "\u1100\u1161")]
    // A decomposition outside the Basic Multilingual Plane.
    [Arguments("\U0001D15E", "\U0001D157\U0001D165")]
    // Compatibility mappings are not canonical: the ligature stays.
    [Arguments("\uFB01", "\uFB01")]
    // The same combining class is not reordered.
    [Arguments("a\u0323\u0316", "a\u0323\u0316")]
    // Lone surrogates stay as they are; a pair after a decomposable code point is read as one code point.
    [Arguments("é\uD800", "e\u0301\uD800")]
    [Arguments("é\uDC00x", "e\u0301\uDC00x")]
    [Arguments("\uD800é", "\uD800e\u0301")]
    [Arguments("é\U0001F600", "e\u0301\U0001F600")]
    // Three marks of three classes, in every order, and a mark run that ends before a starter.
    [Arguments("a\u0315\u0301\u0323b", "a\u0323\u0301\u0315b")]
    [Arguments("a\u0301\u0323\u0315", "a\u0323\u0301\u0315")]
    [Arguments("\u0301\u0323", "\u0323\u0301")]
    // Hangul: an LV syllable, an LVT syllable, and the last syllable of the block.
    [Arguments("\uD7A3", "\u1112\u1175\u11C2")]
    [Arguments("\uAC00\u0301", "\u1100\u1161\u0301")]
    public async Task Decompose_ReturnsTheCanonicalDecomposition(string value, string expected) =>
        await Assert.That(CanonicalDecomposition.Decompose(value)).IsEqualTo(expected);

    [Test]
    public async Task Decompose_StringWithoutAChange_ReturnsTheSameInstance()
    {
        var value = new string('a', 20);

        await Assert.That(CanonicalDecomposition.Decompose(value)).IsSameReferenceAs(value);
    }

    [Test]
    public async Task Decompose_Null_ThrowsArgumentNullException() =>
        await Assert.That(() => CanonicalDecomposition.Decompose(null!)).Throws<ArgumentNullException>();

    [Test]
    [Arguments("é", "e\u0301", 0)]
    [Arguments("e\u0301", "é", 0)]
    [Arguments("\u212B", "\u00C5", 0)]
    [Arguments("a", "A", -1)]
    [Arguments("e", "é", -1)]
    [Arguments("ab", "abc", -1)]
    // A completely ignorable code point is equal at the tertiary level and differs at the identical level.
    [Arguments("a", "a\u200B", -1)]
    [Arguments("a\u200B", "a\u200C", -1)]
    // The tie-break is the code point order, not the UTF-16 order: U+E0001 (a surrogate pair) is above U+FEFF.
    [Arguments("a\uFEFF", "a\U000E0001", -1)]
    public async Task Compare_Identical_TiesBreakOnTheDecomposedCodePoints(string first, string second, int sign)
    {
        var collation = Create();

        await Assert.That(Math.Sign(collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(collation.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(collation.Compare(first, first)).IsEqualTo(0);
    }

    [Test]
    [Arguments("a", "a\u200B")]
    [Arguments("a\u200B", "a\u200C")]
    public async Task Compare_Tertiary_DoesNotSeeIgnorableCodePoints(string first, string second) =>
        await Assert.That(Create(UcaStrength.Tertiary).Compare(first, second)).IsEqualTo(0);

    [Test]
    [Arguments("é", "e\u0301")]
    [Arguments("\u212B", "\u00C5")]
    public async Task GetHashCode_Identical_IsEqualForEqualStrings(string first, string second)
    {
        var collation = Create();

        await Assert.That(collation.Compare(first, second)).IsEqualTo(0);
        await Assert.That(collation.GetHashCode(first)).IsEqualTo(collation.GetHashCode(second));
    }

    [Test]
    public async Task GetHashCode_Identical_SeparatesStringsThatOnlyTheIdenticalLevelTells()
    {
        var collation = Create();

        await Assert.That(collation.GetHashCode("a")).IsNotEqualTo(collation.GetHashCode("a\u200B"));
    }

    [Test]
    public async Task Compare_IdenticalWithCaseLevel_CombinesTheLevels()
    {
        var collation = Create(caseLevel: true);

        await Assert.That(collation.Compare("é", "e\u0301")).IsEqualTo(0);
        await Assert.That(collation.Compare("a", "A")).IsLessThan(0);
        await Assert.That(collation.Compare("a", "a\u200B")).IsLessThan(0);
    }

    [Test]
    public async Task Constructor_StrengthAboveIdentical_ThrowsArgumentOutOfRangeException() =>
        await Assert
            .That(() => new UcaCollation(Uri, DucetTable.Shared, (UcaStrength)6))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    [Arguments("http://www.w3.org/2013/collation/UCA?strength=identical")]
    [Arguments("http://www.w3.org/2013/collation/UCA?strength=5")]
    public async Task Factory_Identical_ResolvesToACollationThatComparesDecomposedForms(string collationName)
    {
        await Assert.That(UcaCollationFactory.TryCreate(collationName, out var collation)).IsTrue();
        await Assert.That(collation!.Compare("é", "e\u0301")).IsEqualTo(0);
        await Assert.That(collation.Compare("a", "A")).IsLessThan(0);
    }

    [Test]
    [Arguments("http://www.w3.org/2013/collation/UCA?strength=identical;alternate=shifted")]
    [Arguments("http://www.w3.org/2013/collation/UCA?strength=identical;normalization=yes")]
    [Arguments("http://www.w3.org/2013/collation/UCA?strength=identical;strength=primary")]
    public async Task Factory_IdenticalWithAnUnhonoredParameter_IsRefused(string collationName)
    {
        await Assert.That(UcaCollationFactory.TryCreate(collationName, out var collation)).IsFalse();
        await Assert.That(collation).IsNull();
    }
}
