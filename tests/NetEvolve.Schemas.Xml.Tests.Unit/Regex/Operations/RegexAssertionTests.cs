namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Operations;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>The word boundaries and lookaround assertions of the XPath 4.0 syntax, which only the internal syntax switch enables.</summary>
public class RegexAssertionTests
{
    [Test]
    [Arguments("a\\b", "a b", "0,1")]
    [Arguments("\\Bb", "ab", "1,1")]
    [Arguments("a(?=b)", "ab", "0,1")]
    [Arguments("a(?!b)", "abac", "2,1")]
    [Arguments("(?<=a)b", "ab", "1,1")]
    [Arguments("(?<!a)b", "abcb", "3,1")]
    [Arguments("(?=(b))", "ab", "1,0")]
    [Arguments("(?<=a|bc)d", "bcd", "2,1")]
    public async Task Xpath40Syntax_FindsTheMatch(string pattern, string input, string expected) =>
        await Assert.That(Matches(pattern, input, xpath40: true)).IsEqualTo(expected);

    [Test]
    [Arguments("\\b")]
    [Arguments("(?=a)")]
    [Arguments("(?<=a)")]
    [Arguments("(*positive_lookahead:a)")]
    public async Task WithoutTheSwitch_TheAssertionsAreErrors(string pattern) =>
        await Assert.That(Parse(pattern, xpath40: false)).IsNotEqualTo(RegexError.None);

    [Test]
    [Arguments("(?<=a+)b")]
    [Arguments("(?<=(a))b")]
    [Arguments("(?<=)b")]
    [Arguments("(?=a)*")]
    [Arguments("\\b+")]
    [Arguments("^*")]
    [Arguments("(?=a")]
    [Arguments("(*unknown:a)")]
    public async Task Xpath40Syntax_RejectsMisuse(string pattern) =>
        await Assert.That(Parse(pattern, xpath40: true)).IsNotEqualTo(RegexError.None);

    [Test]
    public async Task QuantifiedAnchor_IsAcceptedWithoutTheSwitch() =>
        await Assert.That(Parse("^*", xpath40: false)).IsEqualTo(RegexError.None);

    private static RegexError Parse(string pattern, bool xpath40)
    {
        var parsed = RegexParser.Parse(pattern.AsSpan(), Syntax(xpath40));
        return parsed.Succeeded ? RegexOperations.TryCreate(parsed.Tree!, out _) : parsed.Error;
    }

    private static string Matches(string pattern, string input, bool xpath40)
    {
        var parsed = RegexParser.Parse(pattern.AsSpan(), Syntax(xpath40));
        _ = RegexOperations.TryCreate(parsed.Tree!, out var operations);
        var found = new System.Text.StringBuilder();
        foreach (var match in operations!.EnumerateMatches(input.AsSpan()))
        {
            _ = found
                .Append(found.Length == 0 ? string.Empty : "|")
                .Append(match.Index)
                .Append(',')
                .Append(match.Length);
            break;
        }

        return found.ToString();
    }

    private static RegexSyntax Syntax(bool xpath40) =>
        new(RegexDialect.XPath, NameEdition.Xml10SecondEdition, RegexOptions.None, xpath40);
}
