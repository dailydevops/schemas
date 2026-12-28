namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The collation key of the Unicode collations (Functions and Operators 3.1, 5.3.3, <c>fn:collation-key</c>): the keys of two strings are
/// equal exactly when the collation finds the strings equal, and compared octet by octet they follow <see cref="UcaCollation.Compare"/>.
/// </summary>
public class UcaCollationKeyTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA";

    private static readonly string[] Samples =
    [
        "",
        "a",
        "A",
        "á",
        "Á",
        "a\u0301",
        "ab",
        "aB",
        "b",
        "e",
        "é",
        "e\u0301",
        "z",
        "a b",
        "a-b",
        "ab1",
        "a2",
        "a10",
        "a002",
        "\u0430",
        "\u4E00",
        "\U00020000",
        "\u200B",
        "\uFB01",
        "fi",
        "\uAC00",
        "\u1100\u1161",
    ];

    [Test]
    [Arguments("")]
    [Arguments("?strength=primary")]
    [Arguments("?strength=secondary")]
    [Arguments("?strength=tertiary;caseFirst=upper")]
    [Arguments("?strength=primary;caseLevel=yes")]
    [Arguments("?strength=primary;caseLevel=yes;caseFirst=upper")]
    [Arguments("?strength=quaternary;alternate=shifted")]
    [Arguments("?strength=tertiary;alternate=blanked")]
    [Arguments("?strength=identical")]
    [Arguments("?strength=identical;normalization=yes")]
    [Arguments("?numeric=yes")]
    [Arguments("?backwards=yes")]
    [Arguments("?strength=secondary;backwards=yes;normalization=yes")]
    public async Task TryGetCollationKey_KeyOrderMatchesCompare(string parameters)
    {
        var collation = Resolve(Base + parameters);

        foreach (var first in Samples)
        {
            await Assert.That(collation.TryGetCollationKey(first, out var left)).IsTrue();
            foreach (var second in Samples)
            {
                _ = collation.TryGetCollationKey(second, out var right);
                await Assert
                    .That(Math.Sign(left.AsSpan().SequenceCompareTo(right)))
                    .IsEqualTo(Math.Sign(collation.Compare(first, second)));
            }
        }
    }

    [Test]
    public async Task TryGetCollationKey_EqualStrings_GiveEqualKeysAndFreshArrays()
    {
        var collation = Resolve(Base + "?strength=primary");

        _ = collation.TryGetCollationKey("résumé", out var first);
        _ = collation.TryGetCollationKey("RESUME", out var second);

        await Assert.That(first.AsSpan().SequenceEqual(second)).IsTrue();
        await Assert.That(ReferenceEquals(first, second)).IsFalse();
    }

    [Test]
    public async Task TryGetCollationKey_DifferentStrengths_GiveDifferentKeys()
    {
        _ = Resolve(Base + "?strength=primary").TryGetCollationKey("a", out var primary);
        _ = Resolve(Base + "?strength=secondary").TryGetCollationKey("a", out var secondary);

        await Assert.That(primary!.Length).IsLessThan(secondary!.Length);
    }

    [Test]
    public async Task TryGetCollationKey_Null_Throws()
    {
        var collation = Resolve(Base);

        await Assert.That(() => collation.TryGetCollationKey(null!, out _)).Throws<ArgumentNullException>();
    }

    private static UcaCollation Resolve(string uri)
    {
        var found = UcaCollationFactory.TryCreate(uri, out var collation);
        if (!found || collation is null)
        {
            throw new InvalidOperationException("Not resolved: " + uri);
        }

        return collation;
    }
}
