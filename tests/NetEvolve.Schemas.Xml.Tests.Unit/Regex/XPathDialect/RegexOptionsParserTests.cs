namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.XPathDialect;

using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;

public class RegexOptionsParserTests
{
    [Test]
    [Arguments("", RegexOptions.None)]
    [Arguments("s", RegexOptions.DotAll)]
    [Arguments("m", RegexOptions.MultiLine)]
    [Arguments("i", RegexOptions.IgnoreCase)]
    [Arguments("x", RegexOptions.FreeSpacing)]
    public async Task TryParse_EachFlagAlone(string letters, RegexOptions expected)
    {
        var error = RegexOptionsParser.TryParse(letters, out var flags, out var position);

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(flags).IsEqualTo(expected);
        await Assert.That(position).IsEqualTo(-1);
    }

    [Test]
    [Arguments("sm", RegexOptions.DotAll | RegexOptions.MultiLine)]
    [Arguments("ms", RegexOptions.DotAll | RegexOptions.MultiLine)]
    [Arguments("si", RegexOptions.DotAll | RegexOptions.IgnoreCase)]
    [Arguments("sx", RegexOptions.DotAll | RegexOptions.FreeSpacing)]
    [Arguments("mi", RegexOptions.MultiLine | RegexOptions.IgnoreCase)]
    [Arguments("mx", RegexOptions.MultiLine | RegexOptions.FreeSpacing)]
    [Arguments("ix", RegexOptions.IgnoreCase | RegexOptions.FreeSpacing)]
    [Arguments("smi", RegexOptions.DotAll | RegexOptions.MultiLine | RegexOptions.IgnoreCase)]
    [Arguments("xims", XPathRegex.All)]
    [Arguments("smix", XPathRegex.All)]
    [Arguments("ssmmiixx", XPathRegex.All)]
    [Arguments("iiii", RegexOptions.IgnoreCase)]
    public async Task TryParse_InAnyOrderAndRepeated(string letters, RegexOptions expected)
    {
        var error = RegexOptionsParser.TryParse(letters, out var flags, out _);

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(flags).IsEqualTo(expected);
    }

    // The flag q of Functions and Operators 3.0 and later (#404): the pattern is literal text; it combines with every other flag.
    [Test]
    [Arguments("q", RegexOptions.Literal)]
    [Arguments("qi", RegexOptions.Literal | RegexOptions.IgnoreCase)]
    [Arguments("iq", RegexOptions.Literal | RegexOptions.IgnoreCase)]
    [Arguments("qs", RegexOptions.Literal | RegexOptions.DotAll)]
    [Arguments("qm", RegexOptions.Literal | RegexOptions.MultiLine)]
    [Arguments("qx", RegexOptions.Literal | RegexOptions.FreeSpacing)]
    [Arguments("qqq", RegexOptions.Literal)]
    public async Task TryParse_TheFlagQ_IsTheLiteralOption(string letters, RegexOptions expected)
    {
        var error = RegexOptionsParser.TryParse(letters, out var flags, out var position);

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(flags).IsEqualTo(expected);
        await Assert.That(position).IsEqualTo(-1);
    }

    // The flag c of Functions and Operators 4.0 (#3502): # opens a comment. The function layer rejects it before XPath 4.0.
    [Test]
    [Arguments("c", RegexOptions.Comments)]
    [Arguments("cx", RegexOptions.Comments | RegexOptions.FreeSpacing)]
    [Arguments("cq", RegexOptions.Comments | RegexOptions.Literal)]
    [Arguments("scc", RegexOptions.Comments | RegexOptions.DotAll)]
    public async Task TryParse_FlagC_IsTheCommentsOption(string letters, RegexOptions expected)
    {
        var error = RegexOptionsParser.TryParse(letters, out var flags, out _);

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(flags).IsEqualTo(expected);
    }

    [Test]
    [Arguments("a", 0)]
    [Arguments("S", 0)]
    [Arguments("s m", 1)]
    [Arguments("smixz", 4)]
    [Arguments("é", 0)]
    public async Task TryParse_InvalidLetter_IsACodedErrorAtItsIndex(string letters, int index)
    {
        var error = RegexOptionsParser.TryParse(letters, out var flags, out var position);

        await Assert.That(error).IsEqualTo(RegexError.InvalidFlag);
        await Assert.That(position).IsEqualTo(index);
        await Assert.That(flags).IsEqualTo(RegexOptions.None);
    }
}
