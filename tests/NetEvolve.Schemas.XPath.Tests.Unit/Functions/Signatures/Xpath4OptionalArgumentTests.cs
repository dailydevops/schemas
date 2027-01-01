namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The optional trailing arguments, the positions of <c>fn:remove</c>, and the atomic argument of <c>fn:string-length</c> and
/// <c>fn:normalize-space</c> under XPath 4.0 (Functions and Operators 4.0, baseline qt4cg/qtspecs commit f0c99407). XPath 3.1 and lower keep the
/// stricter types of their signatures.
/// </summary>
public class Xpath4OptionalArgumentTests
{
    [Test]
    [Arguments("contains('A Box', 'A Character String', ())", "boolean:False")]
    [Arguments("contains('abc', 'b', collation:=())", "boolean:True")]
    [Arguments("starts-with('abc', 'a', ())", "boolean:True")]
    [Arguments("ends-with('abc', 'c', collation:=())", "boolean:True")]
    [Arguments("substring-before('database', 'base', ())", "string:data")]
    [Arguments("substring-after('database', 'baseless', ())", "string:")]
    [Arguments("contains-token('abc', 'abc', ())", "boolean:True")]
    [Arguments("count(distinct-values(('a', 'b', 'a'), ()))", "integer:2")]
    [Arguments("collation-key('abc', ()) eq collation-key('abc')", "boolean:True")]
    [Arguments("normalize-unicode('abc', ())", "string:abc")]
    [Arguments("string-join(('a', 'b'), ())", "string:ab")]
    [Arguments("string-join((1, 2, 3), ())", "string:123")]
    [Arguments("round-half-to-even(1.1, ())", "decimal:1")]
    [Arguments("substring('abcde', 3, ())", "string:cde")]
    [Arguments("subsequence(1 to 5, 3, ())", "integer:3, integer:4, integer:5")]
    [Arguments("array:size(array:subarray(['a', 'b', 'c', 'd'], 2, ()))", "integer:3")]
    [Arguments("trace('aspidistra', ())", "string:aspidistra")]
    [Arguments("remove(1 to 10, 3 to 6)", "integer:1, integer:2, integer:7, integer:8, integer:9, integer:10")]
    [Arguments(
        "remove(1 to 10, (2, 2, 2, 4, 2))",
        "integer:1, integer:3, integer:5, integer:6, integer:7, integer:8, integer:9, integer:10"
    )]
    [Arguments("remove(1 to 3, ())", "integer:1, integer:2, integer:3")]
    [Arguments("remove((), 1)", "()")]
    [Arguments("string-length(111)", "integer:3")]
    [Arguments("normalize-space(111)", "string:111")]
    [Arguments("normalize-space(xs:date('2002-01-01'))", "string:2002-01-01")]
    [Arguments("(1 to 100)[string-length(.) = 3]", "integer:100")]
    [Arguments("substring('abcde', 2.4999999999999999999)", "string:bcde")]
    [Arguments("substring('abcde', 1, 2.4999999999999999999)", "string:ab")]
    public async Task AnArgument_ThatXPath40WidensOrMakesOptional_IsAccepted_InXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("() -> string-length()", "integer:0")]
    [Arguments("() -> normalize-space()", "string:")]
    [Arguments("fn:error#0 instance of fn() as empty-sequence()", "boolean:True")]
    [Arguments("fn:error#0 instance of fn() as xs:error", "boolean:True")]
    [Arguments("substring('XY', -9223372036854775805, 9223372036854775807)", "string:X")]
    [Arguments("substring('XY', -18446744073709551615, 18446744073709551617)", "string:X")]
    [Arguments("substring('abcde', 1.5, 2.5)", "string:bcd")]
    [Arguments("substring('abcde', xs:double('NaN'))", "string:")]
    public async Task AnEmptyContextValueTheErrorResultAndExactSubstringArithmetic_FollowXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("function-annotations(1)")]
    [Arguments("function-annotations(())")]
    [Arguments("function-annotations('x')")]
    public async Task FunctionAnnotations_OfAnItemThatIsNoFunction_RaisesXPTY0004_InXPath40(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("contains('abc', 'b', ())")]
    [Arguments("starts-with('abc', 'a', ())")]
    [Arguments("ends-with('abc', 'c', ())")]
    [Arguments("substring-before('abc', 'b', ())")]
    [Arguments("substring-after('abc', 'b', ())")]
    [Arguments("contains-token('abc', 'abc', ())")]
    [Arguments("distinct-values(('a', 'a'), ())")]
    [Arguments("collation-key('abc', ())")]
    [Arguments("normalize-unicode('abc', ())")]
    [Arguments("string-join(('a', 'b'), ())")]
    [Arguments("round-half-to-even(1.1, ())")]
    [Arguments("substring('abcde', 3, ())")]
    [Arguments("subsequence(1 to 5, 3, ())")]
    [Arguments("trace('aspidistra', ())")]
    [Arguments("remove(1 to 10, 3 to 6)")]
    [Arguments("string-length(111)")]
    [Arguments("normalize-space(111)")]
    public async Task TheSameCall_RaisesXPTY0004_BeforeXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPTY0004");
    }
}
