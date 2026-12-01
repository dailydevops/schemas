namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Collations;

/// <summary>
/// The HTML ASCII case-insensitive collation (Functions and Operators 3.1, 5.3.2): the letters A to Z fold to a to z, every other
/// character compares by code point. Nothing here allocates.
/// </summary>
public class HtmlAsciiCaseInsensitiveCollationTests
{
    private const int Warmups = 50;

    private static readonly HtmlAsciiCaseInsensitiveCollation Collation = HtmlAsciiCaseInsensitiveCollation.Instance;

    [Test]
    public async Task Uri_IsTheOneOfTheSpecification() =>
        await Assert
            .That(Collation.Uri)
            .IsEqualTo("http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive");

    [Test]
    public async Task Default_FindsTheCollationByItsUri()
    {
        var found = CollationRegistry.Default.TryResolve(Collation.Uri, null, out var collation);

        await Assert.That(found).IsTrue();
        await Assert.That(collation).IsSameReferenceAs(Collation);
    }

    [Test]
    [Arguments("a", "A", 0)]
    [Arguments("Hello", "hELLO", 0)]
    [Arguments("", "", 0)]
    [Arguments("a", "b", -1)]
    [Arguments("B", "a", 1)]
    [Arguments("abc", "ABCD", -1)]
    [Arguments("ABCD", "abc", 1)]
    [Arguments("a", "", 1)]
    [Arguments("é", "É", 1)]
    [Arguments("É", "é", -1)]
    [Arguments("Z", "[", 1)]
    [Arguments("z", "[", 1)]
    [Arguments("_", "A", -1)]
    [Arguments("_", "a", -1)]
    [Arguments("\U00010000", "�", 1)]
    public async Task Compare_FoldsAsciiLettersOnly(string first, string second, int sign)
    {
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(Collation.Compare(second, first))).IsEqualTo(-sign);
    }

    [Test]
    [Arguments("a", "A", true)]
    [Arguments("abc", "aBc", true)]
    [Arguments("", "", true)]
    [Arguments("a", "ab", false)]
    [Arguments("é", "É", false)]
    [Arguments("ß", "SS", false)]
    [Arguments("\u212A", "k", false)]
    public async Task AreEqual_FoldsAsciiLettersOnly(string first, string second, bool expected)
    {
        await Assert.That(Collation.AreEqual(first, second)).IsEqualTo(expected);
        await Assert.That(Collation.AreEqual(second, first)).IsEqualTo(expected);
    }

    [Test]
    public async Task GetHashCode_IsTheSameForEqualStrings()
    {
        await Assert.That(Collation.GetHashCode("Hello")).IsEqualTo(Collation.GetHashCode("hELLO"));
        await Assert.That(Collation.GetHashCode("")).IsEqualTo(Collation.GetHashCode(""));
        await Assert.That(Collation.GetHashCode("é")).IsNotEqualTo(Collation.GetHashCode("É"));
    }

    [Test]
    [Arguments("Tattoo", "tat", true)]
    [Arguments("Tattoo", "TAT", true)]
    [Arguments("Tattoo", "att", false)]
    [Arguments("Tattoo", "", true)]
    [Arguments("ab", "abc", false)]
    [Arguments("Élan", "élan", false)]
    public async Task StartsWith_FoldsAsciiLettersOnly(string text, string value, bool expected) =>
        await Assert.That(Collation.StartsWith(text, value)).IsEqualTo(expected);

    [Test]
    [Arguments("Tattoo", "TOO", true)]
    [Arguments("Tattoo", "too", true)]
    [Arguments("Tattoo", "tat", false)]
    [Arguments("Tattoo", "", true)]
    [Arguments("ab", "xab", false)]
    [Arguments("caFÉ", "café", false)]
    public async Task EndsWith_FoldsAsciiLettersOnly(string text, string value, bool expected) =>
        await Assert.That(Collation.EndsWith(text, value)).IsEqualTo(expected);

    [Test]
    [Arguments("Tattoo", "TT", 2, 2, true)]
    [Arguments("Tattoo", "t", 0, 1, true)]
    [Arguments("Tattoo", "", 0, 0, true)]
    [Arguments("Tattoo", "z", -1, 2, false)]
    [Arguments("ab", "abc", -1, 3, false)]
    [Arguments("xÉy", "éy", -1, 2, false)]
    [Arguments("a\U0001F600B", "\U0001F600b", 1, 3, true)]
    public async Task TryFind_FoldsAsciiLettersOnly(string text, string value, int index, int length, bool expected)
    {
        var found = Collation.TryFind(text, value, out var at, out var len);

        await Assert.That(found).IsEqualTo(expected);
        await Assert.That(at).IsEqualTo(index);
        if (expected)
        {
            await Assert.That(len).IsEqualTo(length);
        }
    }

    [Test]
    public void Operations_DoNotAllocate()
    {
        const string first = "Abcdef Ünï";
        const string second = "aBCDEF ÜNï";

        AllocationAssert.NoAllocation(() => _ = Collation.Compare(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.AreEqual(first, second), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.GetHashCode(first), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.StartsWith(first, "ABC"), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.EndsWith(first, "Ünï"), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = Collation.TryFind(first, "DEF", out _, out _), warmups: Warmups);
    }
}
