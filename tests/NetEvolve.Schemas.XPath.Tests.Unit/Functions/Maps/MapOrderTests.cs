namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System.Threading;
using System.Threading.Tasks;
using static MapFixture;

/// <summary>The order of the entries of a map: the insertion order, the same in every process and on every target (design #100).</summary>
public class MapOrderTests
{
    [Test]
    [Arguments(
        "string-join(map:keys(map { 'c' : 1, 'a' : 2, 'b' : 3, 'zz' : 4, 'abc' : 5 }), ',')",
        "string:c,a,b,zz,abc"
    )]
    [Arguments("string-join(map:keys(map:merge((map { 'x' : 1 }, map { 'a' : 2 }))), ',')", "string:x,a")]
    [Arguments("string-join(map:keys(map:put(map { 'b' : 1, 'a' : 2 }, 'b', 9)), ',')", "string:b,a")]
    [Arguments("string-join(map:keys(map:put(map { 'b' : 1, 'a' : 2 }, 'c', 9)), ',')", "string:b,a,c")]
    [Arguments("string-join(map:keys(map:remove(map { 'b' : 1, 'a' : 2, 'c' : 3 }, 'a')), ',')", "string:b,c")]
    [Arguments(
        "string-join(map:keys(map:put(map:remove(map { 'b' : 1, 'a' : 2, 'c' : 3 }, 'b'), 'b', 0)), ',')",
        "string:a,c,b"
    )]
    [Arguments(
        "string-join(map:keys(map:merge((map { 'b' : 1, 'a' : 2 }, map { 'a' : 3, 'c' : 4 }, map { 'b' : 5, 'd' : 6 }), map { 'duplicates' : 'use-last' })), ',')",
        "string:b,a,c,d"
    )]
    [Arguments(
        "string-join(map:keys(map:merge((map { 'b' : 1, 'a' : 2 }, map { 'a' : 3, 'c' : 4 }), map { 'duplicates' : 'combine' })), ',')",
        "string:b,a,c"
    )]
    [Arguments(
        "string-join(map:for-each(map { 'q' : 1, 'p' : 2, 'r' : 3 }, function($k, $v) { $k || $v }), ',')",
        "string:q1,p2,r3"
    )]
    [Arguments(
        "string-join(for $k in map:keys(map { 1.5 : 1, 2 : 2, 1e0 : 3, xs:date('2020-01-01') : 4 }) return string($k), ',')",
        "string:1.5,2,1,2020-01-01"
    )]
    [Arguments(
        "string-join(for $v in map:find(map { 'x' : 1, 'y' : map { 'x' : 2, 'z' : map { 'x' : 3 } } }, 'x')?* return string($v), ',')",
        "string:1,2,3"
    )]
    public async Task Entries_FollowTheInsertionOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }
}
