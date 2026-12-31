namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>map:merge</c> under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): the <c>options</c> argument may be the empty sequence,
/// and the <c>duplicates</c> option may be a function that combines the values of a key that occurs twice. XPath 3.1 keeps its own rules.
/// </summary>
public class MapMergeXpath4Tests
{
    [Test]
    [Arguments(
        "map:merge(({ 'a': 1 }, { 'a': 2 }, { 'a': 3 }), { 'duplicates': fn($a, $b) { $a + $b } })?a",
        "integer:6"
    )]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }, { 'b': 3 }), { 'duplicates': op('-') })?a", "integer:-1")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }, { 'b': 3 }), { 'duplicates': op('-') })?b", "integer:3")]
    [Arguments("map:merge(({ 'a': (1, 2) }, { 'a': 3 }), { 'duplicates': fn($a, $b) { $b } })?a", "integer:3")]
    [Arguments("map:merge(({ 'a': 1 }, { 'b': 2 }), { 'duplicates': fn($a, $b) { error() } })?b", "integer:2")]
    [Arguments(
        "let $m := map:merge(({ 1: 'x' }, { 1.0: 'y' }, { 1e0: 'z' }), { 'duplicates': concat#2 }) return map:size($m) || ':' || $m?1",
        "string:1:xyz"
    )]
    [Arguments("map:size(map:merge(map { }, ()))", "integer:0")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), ())?a", "integer:1")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': 'use-last' })?a", "integer:2")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': fn($a) { 9 } })?a", "integer:9")]
    public async Task Merge_ReadsTheOptionsOfXPath40(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': fn($a, $b) { error() } })", "FOER0000")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': fn($a, $b, $c) { 1 } })", "XPTY0004")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': 'unknown' })", "FOJS0005")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': ('reject', 'combine') })", "XPTY0004")]
    [Arguments("map:merge(({ 'a': 1 }, { 'a': 2 }), { 'duplicates': 'reject' })", "FOJS0003")]
    public async Task Merge_RaisesTheErrorsOfTheDraft_InXPath40(
        string query,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("map:merge(map { }, ())", "XPTY0004")]
    [Arguments(
        "map:merge((map { 'a': 1 }, map { 'a': 2 }), map { 'duplicates': function($a, $b) { $a + $b } })",
        "XPTY0004"
    )]
    [Arguments("map:merge((map { 'a': 1 }, map { 'a': 2 }), map { 'duplicates': 'use-last' })", "")]
    public async Task Merge_IsUnchanged_InXPath31(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo(code);
    }

    [Test]
    [Arguments("map:merge(maps := ?, options := ?) instance of function(map(*)*, map(*)?) as map(*)")]
    [Arguments("map:merge#1 instance of function(map(*)*) as map(*)")]
    public async Task Merge_ReportsTheDeclaredSignature_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }
}
