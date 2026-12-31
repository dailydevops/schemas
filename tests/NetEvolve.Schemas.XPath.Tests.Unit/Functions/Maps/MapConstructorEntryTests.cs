namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// XPath 4.0: an entry of a map constructor without a colon is an expression that produces maps, or JNodes, whose entries join the
/// map; a conditional entry that gives the empty sequence adds nothing. The variable shorthand <c>{ $a }</c> is unchanged.
/// XPath 3.1 and lower keep their grammar.
/// </summary>
public class MapConstructorEntryTests
{
    [Test]
    [Arguments("map:size({ {}, {}, {} })", "integer:0")]
    [Arguments("map:size({ { 'a': 1 }, { 'b': 2 } })", "integer:2")]
    [Arguments("map:size({ (1 to 5) ! { 2 * .: . * . } })", "integer:5")]
    [Arguments("{ (1 to 5) ! { 2 * .: . * . } }?8", "integer:16")]
    [Arguments("{ 'a': 1, { 'b': 2 }, 'c': 3 }?b", "integer:2")]
    [Arguments("{ ({ 'a': 1 }, { 'b': 2 })[. instance of map(*)] }?a", "integer:1")]
    [Arguments("let $m := { 'x': 1 } return map:size({ $m })", "integer:1")]
    [Arguments("let $m := { 'x': 1 } return { $m }?m?x", "integer:1")]
    [Arguments("map:size({ () })", "integer:0")]
    [Arguments("map:size({ (), { 'a': 1 }, () })", "integer:1")]
    [Arguments("map:size(map { { 'a': 1 } })", "integer:1")]
    public async Task AnEntryThatProducesMaps_MergesThem_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "{ 'a': 1, if (current-date() gt xs:date('1900-01-01')) { { 'b': 1 } } } => map:keys() => sort() => string-join(',')",
        "string:a,b"
    )]
    [Arguments(
        "{ 'a': 1, if (current-date() lt xs:date('1900-01-01')) { { 'b': 1 } } } => map:keys() => sort() => string-join(',')",
        "string:a"
    )]
    [Arguments(
        "let $m := { 'x': 1, 'y': 'two', if (current-date() lt xs:date('1900-01-01')) { { 'z': 42 } } } return map:size($m)",
        "integer:2"
    )]
    public async Task AConditionalEntry_AddsItsMapsOrNothing_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map:size(map { 'a', 'b': 2 })")]
    [Arguments("map:size(map { 'a': 2, 3 })")]
    [Arguments("{ 'a': 1, 'b' } => map:keys()")]
    [Arguments("map:size({ 1 })")]
    [Arguments("map:size({ [ 1 ] })")]
    [Arguments("map:size({ { 'a': 1 }, 'b' })")]
    [Arguments("map:size({ concat#2 })")]
    public async Task AnEntryThatProducesAnItemThatIsNoMap_IsXPTY0004_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("{ { 'a': 1 }, { 'b': 2 }, 'a': 3 } => map:keys()")]
    [Arguments("{ { 'a': 1 }, { 'a': 2 } }")]
    [Arguments("{ 'a': 1, { 'a': 2 } }")]
    public async Task ADuplicateKeyInAMergedEntry_IsXQDY0137_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XQDY0137");
    }

    [Test]
    [Arguments("{ 'a': 'A' }/. -> { . }", "{a:A}")]
    [Arguments("{ 'a': 'A' }/a -> { . }", "{a:A}")]
    [Arguments("{ 'a': 'A' }/a -> { .. }", "{a:A}")]
    [Arguments("{ 'a': 'A' }/a -> { ../.. }", "{}")]
    [Arguments("{ 'a': 'A', 'b': 'B' }/* -> { . }", "{a:A,b:B}")]
    public async Task AJNodeEntry_ContributesItsKeyAndValue_OrTheEntriesOfItsMap_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var described = MapFixture.Run(
            $"let $m := ({expression}) return '{{' || string-join(map:keys($m) ! (. || ':' || $m(.)), ',') || '}}'",
            XPathVersion.V40
        );

        await Assert.That(described).IsEqualTo("string:" + expected);
    }

    [Test]
    [Arguments("{ 'a': 'A' }/(., *) -> { . }")]
    [Arguments("({ 'a': 'A' }, { 'a': 'AA' })/a -> { . }")]
    public async Task ADuplicateKeyInJNodeEntries_IsXQDY0137_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XQDY0137");
    }

    [Test]
    [Arguments("let $m := { 'a': 1 } return map:size({ $m?a:true() })")]
    public async Task AQNameAfterTheLookupMark_IsAnXPST0003_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("map { 'a', 'b': 2 }")]
    [Arguments("map { { 'a': 1 } }")]
    [Arguments("map { 'a': 1, 'b' }")]
    public async Task AnEntryWithoutAColon_IsXPST0003_InVersion31(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V31)).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("let $a := 5, $b := 'x' return map:size({ $a, $b })", "integer:2")]
    [Arguments("let $a := 5 return { $a, 'b': 6 }?a", "integer:5")]
    public async Task TheVariableShorthand_IsUnchanged(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }
}
