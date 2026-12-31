namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;

/// <summary>The content sequence of an element or document constructor under XQuery 4.0: a JNode is replaced by its value, arrays are flattened, and a function item is an error.</summary>
public class ComputedContent40Tests
{
    [Test]
    [Arguments("string(element a { { 'x': 'y' }/x })", "y")]
    [Arguments("string(element a { { 'x': (1, 2) }/x })", "1 2")]
    [Arguments("string(element a { [ [ 1, 2 ] ]/1, 3 })", "1 2 3")]
    [Arguments("count(element a { [ parse-xml('<b/>')/b ]/1 }/b)", "1")]
    [Arguments("count(document { [ parse-xml('<b/>')/b ]/1 }/b)", "1")]
    [Arguments("string(element a { ['x', ['y', 'z'], 'w'] })", "x y z w")]
    [Arguments("count(element a { [[], []] }/node())", "0")]
    public async Task Constructor_WithAJNodeOrAnArrayInTheContent_UsesTheValue(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element a { { 'x': { 'y': 1 } }/x }")]
    [Arguments("element a { map { } }")]
    [Arguments("element a { ['a', map { 'k': 1 }] }")]
    [Arguments("document { ['a', true#0] }")]
    public async Task Constructor_WithAFunctionItemInTheContent_IsXQTY0105(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40).Code).IsEqualTo("XQTY0105");
}
