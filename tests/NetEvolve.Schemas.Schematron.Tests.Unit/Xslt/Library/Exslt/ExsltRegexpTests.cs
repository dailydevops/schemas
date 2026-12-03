namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Regular Expressions module (#68): every function through a real schema.</summary>
public class ExsltRegexpTests
{
    private const string Regexp = "<ns prefix=\"regexp\" uri=\"http://exslt.org/regular-expressions\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Regexp}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Arguments("regexp:test('abc', 'b')")]
    [Arguments("not(regexp:test('abc', 'x'))")]
    [Arguments("not(regexp:test('abc', '^b'))")]
    [Arguments("regexp:test('abc', '^a')")]
    [Arguments("regexp:test('abc', 'c$')")]
    [Arguments("regexp:test('abc', '^abc$')")]
    [Arguments("not(regexp:test('ABC', 'b'))")]
    [Arguments("regexp:test('ABC', 'b', 'i')")]
    [Arguments("regexp:test('ABC', 'b', 'gi')")]
    [Arguments("regexp:test('ABC', 'b', 'g') = false()")]
    [Arguments("regexp:test('', 'a') = false()")]
    [Arguments("regexp:test(zzz, 'a') = false()")]
    [Arguments("regexp:test('a.c', 'a\\.c')")]
    [Arguments("not(regexp:test('abc', 'a\\.c'))")]
    [Arguments("regexp:test('2001-10-26', '^[0-9]{4}-[0-9]{2}-[0-9]{2}$')")]
    [Arguments("regexp:test(b, '^[0-9]+$')")]
    [Arguments("regexp:test('abc', 'x*')")]
    [Arguments("regexp:test('a', 'a', 'x')")]
    [Arguments("regexp:replace('a-b-c', '-', 'g', '+') = 'a+b+c'")]
    [Arguments("regexp:replace('a-b-c', '-', '', '+') = 'a+b-c'")]
    [Arguments("regexp:replace('a-b-c', '-', 'i', '+') = 'a+b-c'")]
    [Arguments("regexp:replace('aAbB', 'a', 'gi', '_') = '__bB'")]
    [Arguments("regexp:replace('aAbB', 'a', 'g', '_') = '_AbB'")]
    [Arguments("regexp:replace('abc', 'x', 'g', '+') = 'abc'")]
    [Arguments("regexp:replace('abc', 'b', 'g', '') = 'ac'")]
    [Arguments("regexp:replace('abc', 'b', '', '$1') = 'a$1c'")]
    [Arguments("regexp:replace('abc', 'b', 'g', '\\') = 'a\\c'")]
    [Arguments("regexp:replace('abc', '(b)', 'g', '[$0]') = 'a[$0]c'")]
    [Arguments("regexp:replace('abc', 'x*', 'g', '-') = '-a-b-c-'")]
    [Arguments("regexp:replace('abc', 'x*', '', '-') = '-abc'")]
    [Arguments("regexp:replace('', 'x*', 'g', '-') = '-'")]
    [Arguments("regexp:replace('aab', 'a*', 'g', '-') = '--b-'")]
    [Arguments("regexp:replace('hello world', 'o', 'g', '0') = 'hell0 w0rld'")]
    [Arguments("regexp:replace(zzz, 'a', 'g', 'b') = ''")]
    [Arguments("regexp:replace(b, '[0-9]', 'g', '#') = '##'")]
    [Arguments("count(regexp:match('abc123', '([a-z]+)([0-9]+)')) = 3")]
    [Arguments("regexp:match('abc123', '([a-z]+)([0-9]+)')[1] = 'abc123'")]
    [Arguments("regexp:match('abc123', '([a-z]+)([0-9]+)')[2] = 'abc'")]
    [Arguments("regexp:match('abc123', '([a-z]+)([0-9]+)')[3] = '123'")]
    [Arguments("local-name(regexp:match('abc', 'b')[1]) = 'match'")]
    [Arguments("namespace-uri(regexp:match('abc', 'b')[1]) = ''")]
    [Arguments("count(regexp:match('abc', 'b')) = 1")]
    [Arguments("count(regexp:match('a1b2c3', '[0-9]')) = 1")]
    [Arguments("count(regexp:match('a1b2c3', '[0-9]', 'g')) = 3")]
    [Arguments("regexp:match('a1b2c3', '[0-9]', 'g')[2] = '2'")]
    [Arguments("count(regexp:match('a1b2c3', '([a-z])([0-9])', 'g')) = 3")]
    [Arguments("regexp:match('a1b2c3', '([a-z])([0-9])', 'g')[3] = 'c3'")]
    [Arguments("count(regexp:match('abc', 'x')) = 0")]
    [Arguments("count(regexp:match('abc', 'x', 'g')) = 0")]
    [Arguments("count(regexp:match('', 'x')) = 0")]
    [Arguments("count(regexp:match(zzz, 'x')) = 0")]
    [Arguments("count(regexp:match('ABC', 'b')) = 0")]
    [Arguments("regexp:match('ABC', 'b', 'i')[1] = 'B'")]
    [Arguments("regexp:match('ABAB', 'b', 'gi')[2] = 'B'")]
    [Arguments("count(regexp:match('a', '(a)|(b)')) = 3")]
    [Arguments("string(regexp:match('a', '(a)|(b)')[3]) = ''")]
    [Arguments("regexp:match('a', '(a)|(b)')[2] = 'a'")]
    [Arguments("count(regexp:match('abc', 'x*', 'g')) = 4")]
    [Arguments("regexp:match('2001-10-26', '([0-9]+)-([0-9]+)-([0-9]+)')[4] = '26'")]
    [Arguments("regexp:match(b, '[0-9]+')[1] + 1 = 13")]
    [Arguments("count(regexp:match('a1', '(?:a)(1)')) = 2")]
    [Arguments("regexp:match('&lt;b>x&lt;/b>', '&lt;(.+?)>')[2] = 'b'")]
    [Test]
    public async Task Regexp_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a><b>12</b></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Arguments("regexp:test('a', '(')")]
    [Arguments("regexp:replace('a', '(', 'g', 'b') = ''")]
    [Arguments("count(regexp:match('a', '[')) = 0")]
    [Test]
    public async Task Regexp_Function_WithAnInvalidPattern_FailsTheEvaluation(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a/>");

        await Assert.That(result.Issues.Any(i => i.Message.Contains("failed", StringComparison.Ordinal))).IsFalse();
        await Assert.That(result.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Regexp_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "regexp:test('a', 'a')"));

        await Assert.That(failure).IsNotNull();
    }
}
