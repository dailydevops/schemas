namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Strings module (#68): every function through a real schema.</summary>
public class ExsltStringsTests
{
    private const string Strings = "<ns prefix=\"str\" uri=\"http://exslt.org/strings\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Strings}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Test]
    [Arguments("string-join(str:tokenize('a b  c'), '|') = 'a|b|c'")]
    [Arguments("string-join(str:tokenize('2001-06-03T11:40:23', '-T:'), '|') = '2001|06|03|11|40|23'")]
    [Arguments("string-join(str:tokenize('a, simple, list', ', '), '|') = 'a|simple|list'")]
    [Arguments("string-join(str:tokenize('abc', ''), '|') = 'a|b|c'")]
    [Arguments("count(str:tokenize('')) = 0")]
    [Arguments("count(str:tokenize('   ')) = 0")]
    [Arguments("string-join(str:tokenize(concat(b[2], '3', b[3]), '3'), '|') = '1|2'")]
    [Arguments("string-join(str:split('a, simple, list', ', '), '|') = 'a|simple|list'")]
    [Arguments("string-join(str:split('a b c'), '|') = 'a|b|c'")]
    [Arguments("string-join(str:split('abc', ''), '|') = 'a|b|c'")]
    [Arguments("string-join(str:split('a,,b', ','), '|') = 'a||b'")]
    [Arguments("string-join(str:split('a-b', '-x'), '|') = 'a-b'")]
    [Arguments("count(str:split('')) = 0")]
    [Arguments("str:padding(6, '-') = '------'")]
    [Arguments("str:padding(5, 'ab') = 'ababa'")]
    [Arguments("str:padding(3) = '   '")]
    [Arguments("str:padding(0, 'x') = ''")]
    [Arguments("str:padding(-2, 'x') = ''")]
    [Arguments("str:padding(number('x'), 'x') = ''")]
    [Arguments("str:padding(3, '') = ''")]
    [Arguments("str:padding(2.6, 'x') = 'xxx'")]
    [Arguments("str:align('left', '--------------', 'left') = 'left----------'")]
    [Arguments("str:align('right', '--------------', 'right') = '---------right'")]
    [Arguments("str:align('center', '--------------', 'center') = '----center----'")]
    [Arguments("str:align('x', '-----', 'center') = '--x--'")]
    [Arguments("str:align('x', '----', 'center') = '-x--'")]
    [Arguments("str:align('abc', '-----') = 'abc--'")]
    [Arguments("str:align('abc', '-----', 'unknown') = 'abc--'")]
    [Arguments("str:align('abcdef', '---', 'left') = 'abc'")]
    [Arguments("str:align('abcdef', '---', 'right') = 'def'")]
    [Arguments("str:align('abcdef', '---', 'center') = 'bcd'")]
    [Arguments("str:align('', '--', 'right') = '--'")]
    [Arguments("str:align('abc', '', 'left') = ''")]
    [Arguments("str:concat(b) = '312'")]
    [Arguments("str:concat(/a/d) = ''")]
    [Arguments("str:concat((b[3], b[1])) = '23'")]
    [Arguments(
        "str:encode-uri('http://www.example.com/my resume.html', false()) = 'http://www.example.com/my%20resume.html'"
    )]
    [Arguments(
        "str:encode-uri('http://www.example.com/my resume.html', true()) = 'http%3A%2F%2Fwww.example.com%2Fmy%20resume.html'"
    )]
    [Arguments("str:encode-uri('a-b_c.d!e~f*g(h)i''j', true()) = 'a-b_c.d!e~f*g(h)i''j'")]
    [Arguments("str:encode-uri('a&amp;b=c', false()) = 'a&amp;b=c'")]
    [Arguments("str:encode-uri('100%', false()) = '100%25'")]
    [Arguments("str:encode-uri('é', true()) = '%C3%A9'")]
    [Arguments("str:encode-uri('é', true(), 'ISO-8859-1') = '%E9'")]
    [Arguments("str:encode-uri('é', true(), 'utf-8') = '%C3%A9'")]
    [Arguments("str:encode-uri('é', true(), 'US-ASCII') = '%3F'")]
    [Arguments("str:encode-uri('é', true(), 'no-such-encoding') = ''")]
    [Arguments("str:encode-uri('😀', true()) = '%F0%9F%98%80'")]
    [Arguments("str:encode-uri('', true()) = ''")]
    [Arguments("str:decode-uri('http://www.example.com/my%20resume.html') = 'http://www.example.com/my resume.html'")]
    [Arguments("str:decode-uri('%C3%A9') = 'é'")]
    [Arguments("str:decode-uri('%E9', 'ISO-8859-1') = 'é'")]
    [Arguments("str:decode-uri('%e9', 'iso-8859-1') = 'é'")]
    [Arguments("str:decode-uri('100%') = '100%'")]
    [Arguments("str:decode-uri('%zz') = '%zz'")]
    [Arguments("str:decode-uri('%4') = '%4'")]
    [Arguments("str:decode-uri('a+b') = 'a+b'")]
    [Arguments("str:decode-uri('%F0%9F%98%80') = '😀'")]
    [Arguments("str:decode-uri('%20', 'no-such-encoding') = ''")]
    [Arguments("str:decode-uri('') = ''")]
    [Arguments("str:replace('a common error', ('common', 'error'), ('great', 'trial')) = 'a great trial'")]
    [Arguments("str:replace('abc', ('a', 'b'), ('b', 'a')) = 'bac'")]
    [Arguments("str:replace('abab', 'ab', ()) = ''")]
    [Arguments("str:replace('abc', ('a', 'b'), 'x') = 'xc'")]
    [Arguments("str:replace('abc', '', 'x') = 'abc'")]
    [Arguments("str:replace('aaa', ('aa', 'a'), ('1', '2')) = '12'")]
    [Arguments("str:replace('abc', (), ('x')) = 'abc'")]
    [Arguments("str:replace('', 'a', 'b') = ''")]
    [Arguments("str:replace(b[1], b[1], b[2]) = '1'")]
    public async Task Strings_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a><b>3</b><b>1</b><b>2</b></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Strings_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "str:padding(1) = ' '"));

        await Assert.That(failure).IsNotNull();
    }
}
