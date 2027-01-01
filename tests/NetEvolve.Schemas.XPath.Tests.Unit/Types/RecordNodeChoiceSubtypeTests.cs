namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using static TypeFixture;

/// <summary>
/// The subtype judgment of XPath 4.0 for record tests, name test unions of element, attribute, and document tests, and the choice of item types (#3575),
/// as the conformance cases of <c>misc-Subtyping</c> pose it: the result type of one function against the result type of another.
/// </summary>
public class RecordNodeChoiceSubtypeTests
{
    private static readonly XPathStaticContext V40 = Statics
        .ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("p1", "http://p1.ns/")
        .WithNamespace("p2", "http://p2.ns/")
        .Build();

    private static SequenceTypeInfo Info(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var expression, out _)
            ? SequenceTypeInfo.Bind(((InstanceOfExpression)expression!).Type, V40)
            : throw new InvalidOperationException($"The test type does not parse: {type}");
    }

    private static bool IsSubtype(string sub, string super) =>
        Info($"function() as {sub}").IsSubtypeOf(Info($"function() as {super}"));

    [Test]
    // Records against map, function, and choice tests.
    [Arguments("record(a, b)", "(map(*) | array(*))", true)]
    [Arguments("record(a)", "map(*)", true)]
    [Arguments("record(a, b)", "map(*)", true)]
    [Arguments("record(a)", "map(xs:string, item()*)", true)]
    [Arguments("record(a)", "map(xs:anyAtomicType, item()*)", true)]
    [Arguments("record(a as xs:string)", "map(xs:string, xs:string)", true)]
    [Arguments("record(a as xs:string)", "map(xs:string, xs:integer)", false)]
    [Arguments("record(a)", "map(xs:integer, item()*)", false)]
    [Arguments("record(a)", "function(*)", true)]
    [Arguments("record(a)", "function(xs:anyAtomicType) as item()*", true)]
    [Arguments("record(a)", "function(xs:anyAtomicType) as xs:string?", false)]
    [Arguments("record(a as xs:string)", "function(xs:anyAtomicType) as xs:string?", true)]
    [Arguments("record(a)", "array(*)", false)]
    [Arguments("map(*)", "record(a)", false)]
    [Arguments("record(a)", "record(*)", true)]
    // Records against records.
    [Arguments("record(a, b)", "record(a)", false)]
    [Arguments("record(a)", "record(a, b)", false)]
    [Arguments("record(a, b)", "record(b, a)", true)]
    [Arguments("record(a as xs:integer)", "record(a as xs:decimal)", true)]
    [Arguments("record(a, b as xs:decimal)", "record(a, b as xs:integer)", false)]
    [Arguments("record(a as xs:int?, b)", "record(b, a as xs:int)", false)]
    [Arguments("record(a as xs:int, b)", "record(b, a as xs:int?)", true)]
    public async Task Record_AgainstOtherTypes(string sub, string super, bool expected) =>
        await Assert.That(IsSubtype(sub, super)).IsEqualTo(expected);

    [Test]
    [Arguments("element(a|b)", "element(b|c|a)", true)]
    [Arguments("element(b|c|a)", "element(a|b)", false)]
    [Arguments("element(p1:a)", "element(p1:*)", true)]
    [Arguments("element(p1:*)", "element(p1:a)", false)]
    [Arguments("element(p1:*)", "element(p1:*|p2:*)", true)]
    [Arguments("element(p1:a)", "element(p2:*)", false)]
    [Arguments("element(a|b)", "element(*:a|*:b)", true)]
    [Arguments("element(*:a)", "element(a)", false)]
    [Arguments("element(a|b)", "element(a)", false)]
    [Arguments("element(a)", "element(a|b)", true)]
    [Arguments("element(a|b)", "element()", true)]
    [Arguments("element()", "element(a|b)", false)]
    [Arguments("element(a|b)", "(element(a) | element(b))", true)]
    [Arguments("element(a|b)", "(element(a) | element(c))", false)]
    [Arguments("attribute(a|b)", "(attribute(a) | attribute(b))", true)]
    [Arguments("attribute(a|b)", "attribute(b|a)", true)]
    [Arguments("document-node(element(a))", "document-node(*)", true)]
    [Arguments("document-node(*)", "document-node(element(a))", false)]
    [Arguments("document-node()", "document-node(*)", false)]
    [Arguments("document-node(element(a))", "document-node()", true)]
    [Arguments("document-node(a|b)", "(document-node(a) | document-node(b) | document-node(c))", true)]
    [Arguments("document-node(a|b)", "(document-node(a) | document-node(c))", false)]
    public async Task Node_NameTests(string sub, string super, bool expected) =>
        await Assert.That(IsSubtype(sub, super)).IsEqualTo(expected);

    [Test]
    [Arguments("node()", "(xnode() | jnode())", true)]
    [Arguments("node()", "(xnode() | xs:string)", false)]
    [Arguments(
        "xnode()",
        "(element() | attribute() | text() | comment() | processing-instruction() | document-node() | namespace-node())",
        true
    )]
    [Arguments(
        "xnode()",
        "(element() | attribute() | text() | comment() | processing-instruction() | document-node())",
        false
    )]
    [Arguments(
        "node()",
        "(element() | attribute() | text() | comment() | processing-instruction() | document-node() | namespace-node() | jnode())",
        true
    )]
    [Arguments("item()", "(node() | jnode() | xs:anyAtomicType | function(*))", true)]
    [Arguments("item()", "(node() | xs:anyAtomicType | function(*))", true)]
    [Arguments("item()", "(node() | xs:anyAtomicType)", false)]
    [Arguments("item()", "(xs:string | xs:integer)", false)]
    public async Task Choice_SplitsTheSubtypeIntoItsParts(string sub, string super, bool expected) =>
        await Assert.That(IsSubtype(sub, super)).IsEqualTo(expected);
}
