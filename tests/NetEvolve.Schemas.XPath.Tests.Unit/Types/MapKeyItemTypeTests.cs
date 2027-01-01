namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>XPath 4.0 map types with an arbitrary item type as the key type.</summary>
public class MapKeyItemTypeTests
{
    [Test]
    [Arguments("map{1: 1, 'a': 2} instance of map(item(), xs:integer)", "boolean:True")]
    [Arguments("map{1: 'a'} instance of map(item(), xs:integer)", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(enum('a', 'b'), xs:integer)", "boolean:True")]
    [Arguments("map{'c': 1} instance of map(enum('a', 'b'), xs:integer)", "boolean:False")]
    [Arguments("map{1: 1} instance of map(enum('1'), xs:integer)", "boolean:False")]
    [Arguments("map{'a': 1} instance of map((xs:string), xs:integer)", "boolean:True")]
    [Arguments("map{1: 1} instance of map(xs:numeric, xs:integer)", "boolean:True")]
    [Arguments("map{'a': 1} instance of map(xs:numeric, xs:integer)", "boolean:False")]
    [Arguments("map{'a': 1} instance of map((xs:integer | enum('a')), xs:integer)", "boolean:True")]
    [Arguments("map{'a': 1} instance of map((xs:integer | node()), xs:integer)", "boolean:False")]
    [Arguments("map{} instance of map(node(), item())", "boolean:True")]
    [Arguments("map{'a': 1} instance of map(node(), item())", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(element(a), item())", "boolean:False")]
    [Arguments("map{} instance of map(record(a), item())", "boolean:True")]
    [Arguments("map{'a': 1} instance of map(record(a), item())", "boolean:False")]
    [Arguments("map{} instance of map(record(*), item())", "boolean:True")]
    [Arguments("map{} instance of map(fn(*), item())", "boolean:True")]
    [Arguments("map{'a': 1} instance of map(function(*), item())", "boolean:False")]
    [Arguments("map{} instance of map(map(*), item())", "boolean:True")]
    [Arguments("map{'a': 1} instance of map(map(*), item())", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(array(*), item())", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(jnode(), item())", "boolean:False")]
    public async Task InstanceOf_MapTypeWithAnItemTypeAsKey_MatchesTheKeys(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:string", "item()", true)]
    [Arguments("item()", "xs:anyAtomicType", true)]
    [Arguments("node()", "xs:anyAtomicType", true)]
    [Arguments("item()", "xs:string", false)]
    [Arguments("enum('a')", "item()", true)]
    [Arguments("enum('a')", "xs:string", true)]
    [Arguments("xs:string", "enum('a')", false)]
    [Arguments("enum('a')", "enum('a', 'b')", true)]
    [Arguments("enum('a', 'b')", "enum('a')", false)]
    [Arguments("node()", "node()", true)]
    [Arguments("element()", "node()", true)]
    [Arguments("node()", "element()", false)]
    [Arguments("node()", "xs:string", false)]
    [Arguments("xs:string", "node()", false)]
    [Arguments("fn(*)", "function(*)", true)]
    [Arguments("map(*)", "map(*)", true)]
    [Arguments("map(*)", "fn(*)", true)]
    [Arguments("record(*)", "record(*)", true)]
    [Arguments("xs:integer", "(xs:integer | xs:string)", true)]
    [Arguments("xs:date", "(xs:integer | xs:string)", false)]
    [Arguments("(xs:integer | xs:string)", "(xs:string | xs:decimal)", true)]
    [Arguments("(xs:integer | xs:string)", "xs:string", false)]
    public async Task InstanceOf_FunctionReturningAMapType_ComparesTheKeyTypes(
        string key,
        string required,
        bool expected
    ) =>
        await Assert
            .That(
                Run(
                    $"function() as map({key}, xs:integer) {{ map{{}} }} instance of function() as map({required}, xs:integer)"
                )
            )
            .IsEqualTo(expected ? "boolean:True" : "boolean:False");

    [Test]
    public async Task Treat_MapTypeWithAnItemTypeAsKey_ReturnsTheMap() =>
        await Assert.That(Run("(map{'a': 1} treat as map(item(), item()))?a")).IsEqualTo(Run("1"));

    [Test]
    public async Task Coercion_ToAMapTypeWithAnItemTypeAsKey_KeepsTheEntries() =>
        await Assert.That(Run("function($m as map(item(), item())) { $m?a }(map{'a': 1})")).IsEqualTo(Run("1"));

    [Test]
    public async Task Coercion_OfAnAtomicKeyToANodeKeyType_FailsWithXPTY0004() =>
        await Assert
            .That(
                FunctionItemFixture.Code(
                    "function($m as map(node(), item())) { $m }(map{'a': 1})",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("XPTY0004");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
