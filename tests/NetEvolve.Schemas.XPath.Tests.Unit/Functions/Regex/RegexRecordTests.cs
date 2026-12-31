namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:regex</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15): it returns a <c>fn:compiled-regex-record</c>, which
/// is a map of the fields <c>pattern</c> and <c>flags</c> and of function items over the regular expression functions. It is visible in XPath 4.0 only.
/// </summary>
public class RegexRecordTests
{
    private static string Eval(string query)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments(1, true)]
    [Arguments(2, true)]
    [Arguments(0, false)]
    [Arguments(3, false)]
    public async Task Registry_ResolvesTheArities_InXPath40Only(
        int arity,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31, XPathVersion.V40 })
        {
            var resolved = Delta3Harness.TryResolve("regex", arity, out _, version);
            await Assert.That(resolved).IsEqualTo(expected && version == XPathVersion.V40);
        }
    }

    [Test]
    [Arguments("regex('a+')")]
    [Arguments("regex('a+', 'i')")]
    [Arguments("regex('a+', ())")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // The result is a map, not a new kind of item.
    [Arguments("regex('a+') instance of map(*)", "true")]
    [Arguments("regex('a+') instance of function(*)", "true")]
    [Arguments("map:size(regex('a+'))", "7")]
    [Arguments("map:keys(regex('a+'))", "pattern|flags|matches|tokenize|replace|analyze-string|matching-segments")]
    // The fields pattern and flags; the flags are the empty string when none are supplied.
    [Arguments("regex('a+')?pattern", "a+")]
    [Arguments("regex('a+')?flags", "")]
    [Arguments("regex('a+', ())?flags", "")]
    [Arguments("regex('a+', 'is')?flags", "is")]
    [Arguments("regex('a+', 'i')?pattern instance of xs:string", "true")]
    // The fields that hold function items, with the arity that the draft gives them.
    [Arguments("regex('a+')?matches instance of function(xs:string) as xs:boolean", "true")]
    [Arguments("regex('a+')?tokenize instance of function(xs:string) as xs:string*", "true")]
    [Arguments("regex('a+')?replace instance of function(xs:string, xs:string) as xs:string", "true")]
    [Arguments("function-arity(regex('a+')?matches)", "1")]
    [Arguments("function-arity(regex('a+')?tokenize)", "1")]
    [Arguments("function-arity(regex('a+')?replace)", "2")]
    [Arguments("function-arity(regex('a+')?analyze-string)", "1")]
    [Arguments("function-arity(regex('a+')?matching-segments)", "1")]
    public async Task Record_HasTheFieldsOfTheDraft(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // The examples of the draft.
    [Arguments("let $regex := regex('^a.*a+$') return ('alpha', 'beta', 'gamma', 'delta')[$regex?matches(.)]", "alpha")]
    [Arguments(
        "let $regex := regex('kiki', 'i') return some $k in ('Kikeriki!', 'Kikikerikih!!') satisfies $regex?matches($k)",
        "true"
    )]
    // The field functions are defined as the regular expression functions over the pattern and the flags of the record.
    [Arguments("regex('b+')?matches('abba')", "true")]
    [Arguments("regex('b+')?matches('aaa')", "false")]
    [Arguments("regex('B+', 'i')?matches('abba')", "true")]
    [Arguments("regex('\\s*,\\s*')?tokenize('a , b,c')", "a|b|c")]
    [Arguments("regex('Q', 'i')?tokenize('1q2Q3')", "1|2|3")]
    [Arguments("regex('[0-9]+')?replace('a12b3', '#')", "a#b#")]
    [Arguments("regex('([a-z])([0-9])')?replace('a1b2', '$2$1')", "1a2b")]
    [Arguments("regex('.', 'q')?replace('a.b.c', '-')", "a-b-c")]
    [Arguments("regex('b+')?analyze-string('abba') instance of element(fn:analyze-string-result)", "true")]
    [Arguments("count(regex('b+')?analyze-string('abbacb')/*)", "4")]
    [Arguments("string(regex('b+')?analyze-string('abbacb')/fn:match[1])", "bb")]
    [Arguments("string(regex('(b)(c)?')?analyze-string('ab')/fn:match/fn:group[@nr = 1])", "b")]
    // One record gives the same results as the pattern string in the existing functions.
    [Arguments("let $r := regex('o+', 'i') return $r?matches('FOO') = matches('FOO', 'o+', 'i')", "true")]
    [Arguments(
        "let $r := regex('o+', 'i') return deep-equal($r?tokenize('fOOxoy'), tokenize('fOOxoy', 'o+', 'i'))",
        "true"
    )]
    [Arguments(
        "let $r := regex('o+', 'i') return $r?replace('fOOxoy', '_') = replace('fOOxoy', 'o+', '_', 'i')",
        "true"
    )]
    // The record is reusable and can be passed around.
    [Arguments("let $r := regex('a') return for $s in ('a', 'b', 'ca') return $r?matches($s)", "true|false|true")]
    [Arguments("let $f := regex('a')?matches return ('a', 'b') ! $f(.)", "true|false")]
    [Arguments("regex('a*')?replace('abc', 'x')", "xxbxcx")]
    [Arguments("regex('x*')?tokenize('abc')", "a|b|c")]
    [Arguments("let $r := regex('x') return $r('flags')", "")]
    [Arguments("let $r := regex('x', 'i') return $r('flags')", "i")]
    public async Task Record_FunctionsMatchTheRegularExpressionFunctions(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // FORX0002: the pattern is invalid.
    [Arguments("regex('(')", "FORX0002")]
    [Arguments("regex('[a')", "FORX0002")]
    [Arguments("regex('a', 'i')?pattern", "")]
    // FORX0001: the flags are invalid.
    [Arguments("regex('a', 'z')", "FORX0001")]
    [Arguments("regex('a', 'ii z')", "FORX0001")]
    [Arguments("regex('a', ' ')", "FORX0001")]
    // The error is raised by fn:regex itself, not only when a field function is first called.
    [Arguments("let $r := regex('(') return 1", "FORX0002")]
    // The field functions keep the errors of the functions that define them.
    [Arguments("regex('a')?replace('abc', '$')", "FORX0004")]
    [Arguments("regex('a*')?analyze-string('abc')", "FORX0003")]
    [Arguments("regex(1)", "XPTY0004")]
    [Arguments("regex(('a', 'b'))", "XPTY0004")]
    [Arguments("regex('a', ('i', 's'))", "XPTY0004")]
    [Arguments("regex('a')?matches(1)", "XPTY0004")]
    public async Task Errors_FollowTheDraft(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("matches('a', 'a')", "true")]
    [Arguments("tokenize('a b', ' ')", "a|b")]
    [Arguments("replace('abc', 'b', 'x')", "axc")]
    public async Task RegularExpressionFunctions_KeepWorking_InXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }
}
