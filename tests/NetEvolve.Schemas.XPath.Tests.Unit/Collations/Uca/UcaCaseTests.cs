namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The case parameters and the quaternary strength of the Unicode collation (UTS #10; UTS #35, Part 5, case parameters; Functions and
/// Operators 3.1, 5.3.4): <c>caseLevel</c> adds a case-only level after the secondary level, <c>caseFirst=upper</c> sorts uppercase before
/// lowercase, and, with <c>alternate=non-ignorable</c>, the quaternary level has nothing to compare. The cases with a QT3 identifier are
/// the ones of <c>misc-UCACollation</c> (UCA-params).
/// </summary>
public class UcaCaseTests
{
    private const string Uri = "http://www.w3.org/2013/collation/UCA";
    private const int Warmups = 50;

    private static UcaCollation Create(
        UcaStrength strength,
        bool caseLevel = false,
        UcaCaseFirst caseFirst = UcaCaseFirst.Off
    ) => new(Uri, DucetTable.Shared, strength, caseLevel, caseFirst);

    [Test]
    // UCA-params-022, 023, 024, 025: Epee against épee and Épee at primary strength.
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "Epee", "épee", 1)]
    [Arguments((int)UcaStrength.Primary, false, (int)UcaCaseFirst.Off, "Epee", "épee", 0)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "Epee", "Épee", 0)]
    [Arguments((int)UcaStrength.Primary, false, (int)UcaCaseFirst.Off, "Epee", "Épee", 0)]
    // UCA-params-026, 027, 028, 029: at secondary strength the accent decides before the case level.
    [Arguments((int)UcaStrength.Secondary, true, (int)UcaCaseFirst.Off, "Epee", "épee", -1)]
    [Arguments((int)UcaStrength.Secondary, false, (int)UcaCaseFirst.Off, "Epee", "épee", -1)]
    [Arguments((int)UcaStrength.Secondary, true, (int)UcaCaseFirst.Off, "Epee", "Épee", -1)]
    [Arguments((int)UcaStrength.Secondary, false, (int)UcaCaseFirst.Off, "Epee", "Épee", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "epee", "Epee", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Upper, "epee", "Epee", 1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Lower, "epee", "Epee", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "abc", "ABC", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "abc", "abd", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "ab", "abc", -1)]
    // A combining mark has no primary weight, so it has no case.
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "á", "a", 0)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "A\u0301", "a", 1)]
    // Two code points that carry two implicit primary weights each have two case weights.
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "\U00020000a", "\U00020000A", -1)]
    [Arguments((int)UcaStrength.Primary, true, (int)UcaCaseFirst.Off, "\U00020000", "\U00020000", 0)]
    public async Task CaseLevel_ComparesCaseAfterTheLevelsBelowTheStrength(
        int strength,
        bool caseLevel,
        int caseFirst,
        string first,
        string second,
        int sign
    )
    {
        var collation = Create((UcaStrength)strength, caseLevel, (UcaCaseFirst)caseFirst);

        await Assert.That(Math.Sign(collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(collation.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(collation.AreEqual(first, second)).IsEqualTo(sign == 0);
        if (sign == 0)
        {
            await Assert.That(collation.GetHashCode(first)).IsEqualTo(collation.GetHashCode(second));
        }
    }

    [Test]
    // UCA-params-030 and 031.
    [Arguments((int)UcaCaseFirst.Upper, "ab", "Ab", 1)]
    [Arguments((int)UcaCaseFirst.Lower, "ab", "Ab", -1)]
    [Arguments((int)UcaCaseFirst.Off, "ab", "Ab", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "a", "A", 1)]
    [Arguments((int)UcaCaseFirst.Upper, "A", "b", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "a", "á", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "á", "A", 1)]
    [Arguments((int)UcaCaseFirst.Upper, "A", "ａ", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "a", "Ａ", 1)]
    [Arguments((int)UcaCaseFirst.Off, "a", "Ａ", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "A", "Ａ", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "Привет", "привет", -1)]
    [Arguments((int)UcaCaseFirst.Upper, "a", "a", 0)]
    public async Task CaseFirst_AtTertiaryStrength_OrdersTheCaseOfTheTertiaryLevel(
        int caseFirst,
        string first,
        string second,
        int sign
    )
    {
        var collation = Create(UcaStrength.Tertiary, caseFirst: (UcaCaseFirst)caseFirst);

        await Assert.That(Math.Sign(collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(collation.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(collation.AreEqual(first, second)).IsEqualTo(sign == 0);
    }

    [Test]
    public async Task CaseLevel_AtTertiaryStrength_TakesTheCaseOutOfTheTertiaryLevel()
    {
        var plain = Create(UcaStrength.Tertiary);
        var withCaseLevel = Create(UcaStrength.Tertiary, caseLevel: true);
        var upperFirst = Create(UcaStrength.Tertiary, caseLevel: true, caseFirst: UcaCaseFirst.Upper);

        // Fullwidth a (tertiary 0x03) against a (0x02) differs in the first element; B (0x08) against b (0x02) in the second.
        await Assert.That(plain.Compare("ａb", "aB")).IsGreaterThan(0);
        await Assert.That(withCaseLevel.Compare("ａb", "aB")).IsLessThan(0);
        await Assert.That(upperFirst.Compare("ａb", "aB")).IsGreaterThan(0);
        await Assert.That(withCaseLevel.Compare("a", "ａ")).IsLessThan(0);
        await Assert.That(withCaseLevel.Compare("A", "Ａ")).IsLessThan(0);
        await Assert.That(withCaseLevel.Compare("a", "A")).IsLessThan(0);
        await Assert.That(upperFirst.Compare("a", "A")).IsGreaterThan(0);
        await Assert.That(withCaseLevel.AreEqual("Ab", "Ab")).IsTrue();
    }

    [Test]
    [Arguments("abc", "aBC", -1)]
    [Arguments("a", "á", -1)]
    [Arguments("ab", "ab", 0)]
    [Arguments("a\0b", "ab", 0)]
    [Arguments("a-b", "ab", -1)]
    public async Task Quaternary_WithNonIgnorable_BehavesAsTertiary(string first, string second, int sign)
    {
        var quaternary = Create(UcaStrength.Quaternary);
        var tertiary = Create(UcaStrength.Tertiary);

        await Assert.That(Math.Sign(quaternary.Compare(first, second))).IsEqualTo(sign);
        await Assert
            .That(Math.Sign(quaternary.Compare(first, second)))
            .IsEqualTo(Math.Sign(tertiary.Compare(first, second)));
        await Assert.That(quaternary.GetHashCode(first)).IsEqualTo(tertiary.GetHashCode(first));
    }

    [Test]
    public async Task Constructor_UndefinedCaseFirst_IsArgumentOutOfRangeException() =>
        await Assert
            .That(() => new UcaCollation(Uri, DucetTable.Shared, UcaStrength.Tertiary, false, (UcaCaseFirst)7))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task TertiaryWeights_OfTheTable_FallIntoTheCaseClasses()
    {
        // The case classes are read from the tertiary weights: 0x02-0x06 lowercase variants, 0x08-0x0C their uppercase variants.
        var collation = Create(UcaStrength.Tertiary, caseLevel: true);

        foreach (
            var (lower, upper) in new[] { ("a", "A"), ("α", "Α"), ("я", "Я"), ("ａ", "Ａ"), ("ⓐ", "Ⓐ"), ("ⅰ", "Ⅰ") }
        )
        {
            await Assert.That(collation.Compare(lower, upper)).IsLessThan(0);
            await Assert.That(Create(UcaStrength.Primary, true).Compare(lower, upper)).IsLessThan(0);
        }
    }

    [Test]
    public void Operations_DoNotAllocate()
    {
        const string first = "Résumé Ωμέγα Привет";
        const string second = "RESUME ωμεγα привет";
        var caseLevel = Create(UcaStrength.Secondary, caseLevel: true, caseFirst: UcaCaseFirst.Upper);
        var upperFirst = Create(UcaStrength.Tertiary, caseFirst: UcaCaseFirst.Upper);

        AllocationAssert.NoAllocation(() => _ = caseLevel.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = upperFirst.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = caseLevel.GetHashCode(first), warmups: Warmups);
    }
}
