namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Operations;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The named capturing subexpressions <c>(?&lt;name&gt;...)</c> and the back-references <c>\k&lt;name&gt;</c> of the XPath 4.0 syntax, which
/// only the internal syntax switch enables (#3503). A name is an ASCII letter followed by ASCII letters and digits.
/// </summary>
public class RegexNamedGroupTests
{
    [Test]
    [Arguments("(?<year>a)", "1=year")]
    [Arguments("(?<year>a)(b)(?<m>c)", "1=year;3=m")]
    [Arguments("(a)(?:b)(?<x>c)", "2=x")]
    [Arguments("(?<A1b2>a)", "1=A1b2")]
    [Arguments("(?<a>(?<b>c))", "1=a;2=b")]
    [Arguments("(a)(b)", "")]
    [Arguments("(?:a)", "")]
    public async Task Names_AreNumberedLikeAnyCapturingGroup(string pattern, string expected) =>
        await Assert.That(Names(pattern)).IsEqualTo(expected);

    [Test]
    [Arguments("^(?<delim>.).*\\k<delim>$", "%true%", "0,6")]
    [Arguments("^(?<delim>.).*\\k<delim>$", "%true%ZZZ", "")]
    [Arguments("(?<x>abc)\\k<x>", "abcabc", "0,6")]
    [Arguments("(?<x>abc)\\k<x>", "abcabd", "")]
    [Arguments("(?<n>a)?b\\k<n>", "aba", "0,3")]
    [Arguments("(?<n>a)?b\\k<n>", "bab", "0,1")]
    [Arguments("(?<n>a)\\1", "aa", "0,2")]
    public async Task BackReference_ByName_ComparesTheCapturedText(string pattern, string input, string expected) =>
        await Assert.That(Find(pattern, input)).IsEqualTo(expected);

    [Test]
    [Arguments("(?<>a)")]
    [Arguments("(?<a")]
    [Arguments("(?<a>")]
    [Arguments("(?<1a>a)")]
    [Arguments("(?<a_b>a)")]
    [Arguments("(?<a-b>a)")]
    [Arguments("(?<a b>a)")]
    [Arguments("(?<\u03A3>a)")]
    [Arguments("(?<a>x)(?<a>y)")]
    [Arguments("(?<a>x)(?<a1>y)(?<a>z)")]
    [Arguments("\\k<a>")]
    [Arguments("(?<a>x)\\k<b>")]
    [Arguments("(?<sigma>x)\\k<SIGMA>")]
    [Arguments("(?<a>\\k<a>)")]
    [Arguments("\\k<a>(?<a>x)")]
    [Arguments("(?<a>x)\\k<>")]
    [Arguments("(?<a>x)\\k")]
    [Arguments("(?<a>x)\\k<")]
    [Arguments("(?<a>x)\\k<a")]
    [Arguments("(?<a>x)\\ka")]
    [Arguments("(?<a>x)[\\k<a>]")]
    [Arguments("(?<a>x)\\k<a_>")]
    public async Task Xpath40Syntax_RejectsInvalidNames(string pattern) =>
        await Assert.That(Parse(pattern, xpath40: true)).IsNotEqualTo(RegexError.None);

    [Test]
    [Arguments("(?<a>x)")]
    [Arguments("(?<a>x)\\k<a>")]
    [Arguments("(x)\\k<a>")]
    public async Task WithoutTheSwitch_NamedGroupsAndNamedBackReferencesAreErrors(string pattern) =>
        await Assert.That(Parse(pattern, xpath40: false)).IsNotEqualTo(RegexError.None);

    [Test]
    [Arguments("(?<=a)b", "ab", "1,1")]
    [Arguments("(?<!a)b", "cb", "1,1")]
    public async Task Lookbehind_IsNotANamedGroup(string pattern, string input, string expected) =>
        await Assert.That(Find(pattern, input)).IsEqualTo(expected);

    [Test]
    [Arguments("(?<year>a)", "year", 1)]
    [Arguments("(?<year>a)(?<m>b)", "m", 2)]
    [Arguments("(?<year>a)(?<m>b)", "Year", -1)]
    [Arguments("(?<year>a)(b)", "", -1)]
    [Arguments("(a)(b)", "a", -1)]
    public async Task GroupNumber_OfAName_IsTheNumberOfThatGroup(string pattern, string name, int expected) =>
        await Assert.That(Operations(pattern, xpath40: true).GetGroupNumber(name)).IsEqualTo(expected);

    private static string Names(string pattern)
    {
        var operations = Operations(pattern, xpath40: true);
        var names = new System.Collections.Generic.List<string>();
        for (var number = 1; number <= operations.GroupCount; number++)
        {
            if (operations.GetGroupName(number) is { } name)
            {
                names.Add($"{number}={name}");
            }
        }

        return string.Join(';', names);
    }

    private static string Find(string pattern, string input)
    {
        foreach (var match in Operations(pattern, xpath40: true).EnumerateMatches(input.AsSpan()))
        {
            return $"{match.Index},{match.Length}";
        }

        return string.Empty;
    }

    private static RegexOperations Operations(string pattern, bool xpath40)
    {
        var parsed = RegexParser.Parse(pattern.AsSpan(), Syntax(xpath40));
        _ = RegexOperations.TryCreate(parsed.Tree!, out var operations);
        return operations!;
    }

    private static RegexError Parse(string pattern, bool xpath40)
    {
        var parsed = RegexParser.Parse(pattern.AsSpan(), Syntax(xpath40));
        return parsed.Succeeded ? RegexOperations.TryCreate(parsed.Tree!, out _) : parsed.Error;
    }

    private static RegexSyntax Syntax(bool xpath40) =>
        new(RegexDialect.XPath, NameEdition.Xml10FifthEdition, RegexOptions.None, xpath40);
}
