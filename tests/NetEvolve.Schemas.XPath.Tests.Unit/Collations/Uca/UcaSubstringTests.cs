namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// Substring matching on collation units (Functions and Operators 3.1, 5.5): a match is minimal, so ignorable characters around it are not
/// part of it, and it never splits a character or a base letter from its combining marks.
/// </summary>
public class UcaSubstringTests
{
    private const string Primary = "?strength=primary";
    private const string Secondary = "?strength=secondary";
    private const string Tertiary = "";
    private const string Shifted = "?alternate=shifted";
    private const string Numeric = "?strength=primary;numeric=yes";
    private const string Identical = "?strength=identical";
    private const string Normalized = "?normalization=yes";

    private static UcaCollation Collation(string parameters)
    {
        _ = UcaCollationFactory.TryCreate("http://www.w3.org/2013/collation/UCA" + parameters, out var collation);
        return collation!;
    }

    [Test]
    [Arguments(Primary, "TATTOO", "t", 0, 1)]
    [Arguments(Primary, "aXbxc", "x", 1, 1)]
    [Arguments(Primary, "abc", "d", -1, 0)]
    [Arguments(Tertiary, "ABC", "b", -1, 0)]
    [Arguments(Shifted, "abcdefghi", "-d-e-f-", 3, 3)]
    [Arguments(Shifted, "abc-def", "c", 2, 1)]
    [Arguments(Shifted, "abc--d", "d", 5, 1)]
    [Arguments(Shifted, "a-b-c", "-", 0, 0)]
    [Arguments(Shifted, "a-b-c", "bc", 2, 3)]
    [Arguments(Primary, "abc", "", 0, 0)]
    [Arguments(Secondary, "é", "e", -1, 0)]
    [Arguments(Secondary, "e\u0301", "e", -1, 0)]
    [Arguments(Secondary, "xe\u0301y", "é", 1, 2)]
    [Arguments(Primary, "e\u0301x", "e", 0, 2)]
    [Arguments(Primary, "\uFB00", "f", -1, 0)]
    [Arguments(Primary, "a\uFB00x", "ff", 1, 1)]
    [Arguments(Primary, "x\U0001D400bc", "a", 1, 2)]
    [Arguments(Numeric, "a123", "12", -1, 0)]
    [Arguments(Numeric, "a12b", "12", 1, 2)]
    [Arguments(Numeric, "x007y", "7", 3, 1)]
    [Arguments(Identical, "xa\u200By", "a", 1, 1)]
    [Arguments(Identical, "a\u200Bb", "a\u200Bb", 0, 3)]
    [Arguments(Identical, "ab", "a\u200Bb", -1, 0)]
    [Arguments(Identical, "xé", "e\u0301", 1, 1)]
    [Arguments(Normalized, "x\u00E1\u0323", "a\u0323\u0301", 1, 2)]
    public async Task TryFind_ReturnsTheFirstMinimalMatch(
        string parameters,
        string text,
        string value,
        int index,
        int length
    )
    {
        var found = Collation(parameters).TryFind(text, value, out var actualIndex, out var actualLength);

        await Assert.That((found, actualIndex, actualLength)).IsEqualTo((index >= 0, index, length));
    }

    [Test]
    [Arguments(Primary, "Résumé", "resu", true)]
    [Arguments(Shifted, "abcdefghi", "-a-b-", true)]
    [Arguments(Shifted, "-abc", "a", true)]
    [Arguments(Primary, "abc", "bc", false)]
    [Arguments(Secondary, "e\u0301", "e", false)]
    [Arguments(Primary, "abc", "", true)]
    public async Task StartsWith_MatchesAtTheStart(string parameters, string text, string value, bool expected) =>
        await Assert.That(Collation(parameters).StartsWith(text, value)).IsEqualTo(expected);

    [Test]
    [Arguments(Primary, "Résumé", "SUME", true)]
    [Arguments(Shifted, "abcdefghi", "-g-h-i-", true)]
    [Arguments(Shifted, "abc-", "c", true)]
    [Arguments(Primary, "abab", "ab", true)]
    [Arguments(Primary, "abc", "ab", false)]
    [Arguments(Primary, "abc", "", true)]
    public async Task EndsWith_MatchesAtTheEnd(string parameters, string text, string value, bool expected) =>
        await Assert.That(Collation(parameters).EndsWith(text, value)).IsEqualTo(expected);
}
