namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using static TypeFixture;

/// <summary>Array and map tests as subtypes of function tests and of each other (XPath 3.1, 2.5.6.2; #2222).</summary>
public class ArrayMapTypeSubtypeTests
{
    private static readonly XPathStaticContext V31 = Statics.ToBuilder().WithVersion(XPathVersion.V31).Build();

    // The shared fixture parses with XPath 2.0 syntax, which has no array, map, or function tests.
    private static SequenceTypeInfo Info(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V31, out var expression, out _)
            ? SequenceTypeInfo.Bind(((InstanceOfExpression)expression!).Type, V31)
            : throw new InvalidOperationException($"The test type does not parse: {type}");
    }

    [Test]
    [Arguments("array(xs:integer)", "function(xs:integer) as xs:integer", true)]
    [Arguments("array(xs:integer)", "function(xs:integer) as xs:decimal", true)]
    [Arguments("array(xs:integer)", "function(xs:integer) as item()*", true)]
    [Arguments("array(xs:integer)", "function(xs:integer) as xs:string", false)]
    [Arguments("array(xs:integer)", "function(xs:string) as xs:integer", false)]
    [Arguments("array(xs:integer)", "function(xs:integer, xs:integer) as xs:integer", false)]
    [Arguments("array(xs:integer*)", "function(xs:integer) as xs:integer*", true)]
    [Arguments("array(xs:integer*)", "function(xs:integer) as xs:integer", false)]
    [Arguments("array(*)", "function(xs:integer) as item()*", true)]
    [Arguments("array(*)", "function(xs:integer) as xs:integer", false)]
    [Arguments("array(*)", "function(*)", true)]
    [Arguments("array(item()*)", "function(xs:integer) as item()*", true)]
    [Arguments("array(xs:integer)", "function(xs:anyAtomicType) as xs:integer", false)]
    [Arguments("map(xs:integer, xs:string)", "function(xs:anyAtomicType) as xs:string?", true)]
    [Arguments("map(xs:integer, xs:string)", "function(xs:anyAtomicType) as xs:string", false)]
    [Arguments("map(xs:integer, xs:string)", "function(xs:integer) as xs:string?", true)]
    [Arguments("map(xs:integer, xs:string+)", "function(xs:anyAtomicType) as xs:string*", true)]
    [Arguments("map(xs:integer, xs:string)", "function(xs:anyAtomicType) as item()*", true)]
    [Arguments("map(xs:integer, xs:string)", "function(xs:anyAtomicType) as xs:integer?", false)]
    [Arguments("map(xs:integer, xs:string)", "function(item()) as xs:string?", false)]
    [Arguments("map(*)", "function(xs:anyAtomicType) as item()*", true)]
    [Arguments("map(*)", "function(xs:anyAtomicType) as xs:string?", false)]
    [Arguments("map(*)", "function(xs:integer) as item()*", true)]
    [Arguments("map(xs:string, empty-sequence())", "function(xs:anyAtomicType) as empty-sequence()", true)]
    public async Task ArrayOrMapType_AgainstATypedFunctionTest(string sub, string super, bool expected) =>
        await Assert.That(Info(sub).IsSubtypeOf(Info(super))).IsEqualTo(expected);

    [Test]
    [Arguments("map(*)", "map(xs:anyAtomicType, item()*)", true)]
    [Arguments("map(*)", "map(xs:string, item()*)", false)]
    [Arguments("map(*)", "map(xs:anyAtomicType, xs:string*)", false)]
    [Arguments("map(*)", "map(*)", true)]
    [Arguments("map(xs:anyAtomicType, item()*)", "map(*)", true)]
    [Arguments("map(xs:integer, xs:string)", "map(xs:anyAtomicType, item()*)", true)]
    [Arguments("array(*)", "array(item()*)", true)]
    [Arguments("array(*)", "array(xs:integer)", false)]
    [Arguments("array(array(xs:integer))", "array(array(*))", true)]
    [Arguments("array(array(*))", "array(array(xs:integer))", false)]
    [Arguments("array(map(xs:string, xs:integer))", "array(map(*))", true)]
    [Arguments("array(map(*))", "array(function(*))", true)]
    [Arguments("array(function(*))", "array(map(*))", false)]
    [Arguments("map(*)", "array(*)", false)]
    [Arguments("array(*)", "map(*)", false)]
    [Arguments("array(*)", "xs:string", false)]
    public async Task ArrayOrMapType_AgainstAnotherArrayOrMapType(string sub, string super, bool expected) =>
        await Assert.That(Info(sub).IsSubtypeOf(Info(super))).IsEqualTo(expected);
}
