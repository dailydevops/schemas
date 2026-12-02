namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.XPathDialect;

using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

public class FullCaseFoldingTests
{
    private const RegexOptions F = RegexOptions.IgnoreCase | RegexOptions.FullCaseFolding;

    [Test]
    public async Task FullCaseFolding_HasTheApprovedValue()
    {
        var value = (int)RegexOptions.FullCaseFolding;
        await Assert.That(value).IsEqualTo(32);
    }

    [Test]
    [Arguments("ss", "ß")]
    [Arguments("ss", "ẞ")]
    [Arguments("ss", "SS")]
    [Arguments("ss", "sS")]
    [Arguments("ss", "ſs")]
    [Arguments("SS", "ß")]
    [Arguments("ß", "ss")]
    [Arguments("ß", "SS")]
    [Arguments("ß", "Ss")]
    [Arguments("ß", "ẞ")]
    [Arguments("ẞ", "ss")]
    [Arguments("straße", "STRASSE")]
    [Arguments("strasse", "STRAßE")]
    [Arguments("ff", "\uFB00")]
    [Arguments("\uFB00", "ff")]
    [Arguments("\uFB00", "FF")]
    [Arguments("\uFB05", "\uFB06")]
    [Arguments("\uFB06", "\uFB05")]
    [Arguments("\uFB05", "ST")]
    [Arguments("st", "\uFB06")]
    [Arguments("ffi", "\uFB03")]
    [Arguments("\uFB03", "ffi")]
    [Arguments("\uFB03", "\uFB00i")]
    [Arguments("\uFB03", "f\uFB01")]
    [Arguments("\uFB03", "FFI")]
    [Arguments("ffi", "\uFB00i")]
    [Arguments("ffi", "f\uFB01")]
    [Arguments("sss", "ßs")]
    [Arguments("sss", "sß")]
    [Arguments("sss", "SSS")]
    [Arguments("ssss", "ßß")]
    [Arguments("ssss", "ßss")]
    [Arguments("ssss", "sßs")]
    [Arguments("ssss", "ssß")]
    [Arguments("xssy", "XßY")]
    [Arguments("xßy", "xSSy")]
    public async Task FullCaseFolding_MatchesTheMultiCodePointFolds(string pattern, string input) =>
        await Assert.That(XPathRegex.Found(pattern, "<" + input + ">", F)).IsEqualTo(input);

    [Test]
    [Arguments("ss", "ß")]
    [Arguments("ß", "ss")]
    [Arguments("ff", "\uFB00")]
    [Arguments("\uFB03", "ffi")]
    public async Task SimpleFolding_IsTheDefault(string pattern, string input) =>
        await Assert.That(XPathRegex.IsMatch(pattern, input, RegexOptions.IgnoreCase)).IsFalse();

    [Test]
    [Arguments("ss", "ß")]
    [Arguments("ß", "ss")]
    [Arguments("ss", "SS")]
    public async Task FullCaseFolding_IsEffectiveOnlyWithIgnoreCase(string pattern, string input) =>
        await Assert.That(XPathRegex.IsMatch(pattern, input, RegexOptions.FullCaseFolding)).IsFalse();

    [Test]
    [Arguments("[ß]", "ss")]
    [Arguments("[s][s]", "ß")]
    [Arguments("[s]s", "ß")]
    [Arguments("s+", "ß")]
    [Arguments("ss?", "ß")]
    [Arguments("s{2}", "ß")]
    [Arguments("(s)s", "ß")]
    [Arguments("s.", "ß")]
    [Arguments(@"\p{Ll}\p{Ll}", "ß")]
    public async Task FullCaseFolding_LeavesClassesQuantifiedItemsAndGroupsAtSingleCodePoints(
        string pattern,
        string input
    ) => await Assert.That(XPathRegex.IsMatch(pattern, input, F)).IsFalse();

    [Test]
    [Arguments("[ß]", "ß")]
    [Arguments("[ß]", "ẞ")]
    [Arguments("[s][s]", "ss")]
    [Arguments("(s)(s)", "SS")]
    public async Task FullCaseFolding_KeepsTheSimpleFoldingInsideClassesAndGroups(string pattern, string input) =>
        await Assert.That(XPathRegex.IsMatch(pattern, input, F)).IsTrue();

    [Test]
    [Arguments("abc")]
    [Arguments("[a-z]+x?")]
    [Arguments("(ab|cd)e{2}")]
    [Arguments("héllo wörld")]
    public async Task FullCaseFolding_LeavesPatternsWithoutMultiFoldsUnchanged(string pattern) =>
        await Assert
            .That(XPathTreeDump.Of(XPathRegex.Tree(pattern, F)))
            .IsEqualTo(XPathTreeDump.Of(XPathRegex.Tree(pattern, RegexOptions.IgnoreCase)));

    [Test]
    public async Task FullCaseFolding_WithAnExplosiveCluster_ReportsTheLimit()
    {
        var result = RegexParser.Parse(new string('s', 40), XPathRegex.Syntax(F));

        await Assert.That(result.Error).IsEqualTo(RegexError.LimitExceeded);
        await Assert.That(result.Position).IsEqualTo(0);
    }

    [Test]
    public async Task FullCaseFolding_InTheXsdDialect_IsAnInvalidFlag()
    {
        var result = RegexParser.Parse(
            "ss",
            new RegexSyntax(RegexDialect.Xsd, NameEdition.Xml10FifthEdition, RegexOptions.FullCaseFolding)
        );

        await Assert.That(result.Error).IsEqualTo(RegexError.InvalidFlag);
    }

    [Test]
    public async Task FlagString_HasNoLetterForFullCaseFolding()
    {
        for (var letter = (char)0x21; letter < 0x7F; letter++)
        {
            _ = RegexOptionsParser.TryParse([letter], out var options, out _);

            await Assert.That(options & RegexOptions.FullCaseFolding).IsEqualTo(RegexOptions.None);
        }
    }
}
