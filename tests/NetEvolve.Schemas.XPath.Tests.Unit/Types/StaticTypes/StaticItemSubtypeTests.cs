namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using static StaticTypeCatalog;

/// <summary>The subtype relation between sequence types (Formal Semantics, 3.3; XPath 3.1, 2.5.6.2) for the item types other than atomic types.</summary>
internal sealed class StaticItemSubtypeTests
{
    [Test]
    [Arguments("item()", "item()", true)]
    [Arguments("node()", "item()", true)]
    [Arguments("element(*)", "item()", true)]
    [Arguments("function(*)", "item()", true)]
    [Arguments("map(*)", "item()", true)]
    [Arguments("array(*)", "item()", true)]
    [Arguments("item()", "node()", false)]
    [Arguments("item()", "function(*)", false)]
    [Arguments("node()", "node()", true)]
    [Arguments("element(*)", "node()", true)]
    [Arguments("attribute(*)", "node()", true)]
    [Arguments("text()", "node()", true)]
    [Arguments("comment()", "node()", true)]
    [Arguments("namespace-node()", "node()", true)]
    [Arguments("processing-instruction()", "node()", true)]
    [Arguments("document-node()", "node()", true)]
    [Arguments("node()", "element(*)", false)]
    [Arguments("element(a)", "element(*)", true)]
    [Arguments("element(*)", "element(a)", false)]
    [Arguments("element(a)", "element(a)", true)]
    [Arguments("element(a)", "element(b)", false)]
    [Arguments("element(a)", "attribute(*)", false)]
    [Arguments("attribute(*)", "element(*)", false)]
    [Arguments("element(a,xs:integer)", "element(a)", true)]
    [Arguments("element(a)", "element(a,xs:integer)", false)]
    [Arguments("element(a,xs:integer)", "element(a,xs:decimal)", true)]
    [Arguments("element(a,xs:decimal)", "element(a,xs:integer)", false)]
    [Arguments("element(a,xs:integer)", "element(*)", true)]
    [Arguments("attribute(a)", "attribute(*)", true)]
    [Arguments("attribute(*)", "attribute(a)", false)]
    [Arguments("attribute(a,xs:integer)", "attribute(a)", true)]
    [Arguments("attribute(a)", "attribute(a,xs:integer)", false)]
    [Arguments("text()", "comment()", false)]
    [Arguments("comment()", "comment()", true)]
    [Arguments("namespace-node()", "text()", false)]
    [Arguments("processing-instruction(x)", "processing-instruction()", true)]
    [Arguments("processing-instruction()", "processing-instruction(x)", false)]
    [Arguments("processing-instruction(x)", "processing-instruction(y)", false)]
    [Arguments("processing-instruction(x)", "comment()", false)]
    [Arguments("document-node(element(a))", "document-node()", true)]
    [Arguments("document-node(element(a))", "document-node(element(*))", true)]
    [Arguments("document-node(element(*))", "document-node(element(a))", false)]
    [Arguments("document-node()", "document-node(element(a))", false)]
    [Arguments("document-node(element(a))", "document-node(element(b))", false)]
    [Arguments("document-node(element(a))", "node()", true)]
    [Arguments("element(a)", "document-node()", false)]
    public async Task Node_FollowsTheKindsTheNamesAndTheAnnotations(string sub, string super, bool expected) =>
        await Assert.That(Parse(sub).IsSubtypeOf(Parse(super))).IsEqualTo(expected);

    [Test]
    [Arguments("function(*)", "function(*)", true)]
    [Arguments("function(xs:integer) as xs:string", "function(*)", true)]
    [Arguments("function(*)", "function(xs:integer) as xs:string", false)]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer) as xs:string", true)]
    [Arguments("function(xs:decimal) as xs:string", "function(xs:integer) as xs:string", true)]
    [Arguments("function(xs:integer) as xs:string", "function(xs:decimal) as xs:string", false)]
    [Arguments("function(xs:integer) as xs:integer", "function(xs:integer) as xs:decimal", true)]
    [Arguments("function(xs:integer) as xs:decimal", "function(xs:integer) as xs:integer", false)]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer) as xs:integer", false)]
    [Arguments("function(xs:integer, xs:integer) as xs:string", "function(xs:integer) as xs:string", false)]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer, xs:integer) as xs:string", false)]
    [Arguments("function(*)", "map(*)", false)]
    [Arguments("function(*)", "array(*)", false)]
    public async Task Function_IsContravariantInTheParametersAndCovariantInTheResult(
        string sub,
        string super,
        bool expected
    ) => await Assert.That(Parse(sub).IsSubtypeOf(Parse(super))).IsEqualTo(expected);

    [Test]
    [Arguments("map(*)", "map(*)", true)]
    [Arguments("map(*)", "function(*)", true)]
    [Arguments("map(*)", "map(xs:anyAtomicType, item()*)", true)]
    [Arguments("map(xs:anyAtomicType, item()*)", "map(*)", true)]
    [Arguments("map(*)", "map(xs:string, item()*)", false)]
    [Arguments("map(xs:string, xs:integer)", "map(*)", true)]
    [Arguments("map(xs:string, xs:integer)", "map(xs:string, xs:decimal)", true)]
    [Arguments("map(xs:string, xs:decimal)", "map(xs:string, xs:integer)", false)]
    [Arguments("map(xs:string, xs:integer)", "map(xs:string, item()*)", true)]
    [Arguments("map(xs:integer, item()*)", "map(xs:anyAtomicType, item()*)", true)]
    [Arguments("map(xs:anyAtomicType, item()*)", "map(xs:integer, item()*)", false)]
    [Arguments("map(xs:string, item()*)", "map(xs:integer, item()*)", false)]
    [Arguments("map(xs:string, xs:integer)", "function(xs:anyAtomicType) as xs:integer?", true)]
    [Arguments("map(xs:string, xs:integer)", "function(xs:string) as xs:integer?", true)]
    [Arguments("map(xs:string, xs:integer)", "function(xs:anyAtomicType) as xs:integer", false)]
    [Arguments("map(xs:string, xs:integer)", "function(xs:integer) as xs:string", false)]
    [Arguments("map(*)", "array(*)", false)]
    [Arguments("array(*)", "map(*)", false)]
    [Arguments("array(*)", "array(*)", true)]
    [Arguments("array(*)", "function(*)", true)]
    [Arguments("array(*)", "array(item()*)", true)]
    [Arguments("array(xs:integer)", "array(*)", true)]
    [Arguments("array(xs:integer)", "array(xs:decimal)", true)]
    [Arguments("array(xs:decimal)", "array(xs:integer)", false)]
    [Arguments("array(xs:integer)", "function(xs:integer) as xs:integer", true)]
    [Arguments("array(xs:integer)", "function(xs:integer) as xs:decimal", true)]
    [Arguments("array(xs:decimal)", "function(xs:integer) as xs:integer", false)]
    [Arguments("array(xs:integer)", "function(xs:string) as xs:integer?", false)]
    public async Task MapAndArray_FollowTheirMembersAndTheirFunctionSignature(
        string sub,
        string super,
        bool expected
    ) => await Assert.That(Parse(sub).IsSubtypeOf(Parse(super))).IsEqualTo(expected);

    [Test]
    [Arguments("empty-sequence()", "empty-sequence()", true)]
    [Arguments("empty-sequence()", "element(a)?", true)]
    [Arguments("empty-sequence()", "element(a)*", true)]
    [Arguments("empty-sequence()", "element(a)", false)]
    [Arguments("empty-sequence()", "element(a)+", false)]
    [Arguments("element(a)", "empty-sequence()", false)]
    [Arguments("element(a)?", "empty-sequence()", false)]
    [Arguments("element(a)", "element(*)?", true)]
    [Arguments("element(a)+", "node()*", true)]
    [Arguments("element(a)*", "element(a)+", false)]
    [Arguments("node()*", "element(a)*", false)]
    [Arguments("item()*", "item()*", true)]
    [Arguments("element(a)*", "item()*", true)]
    [Arguments("item()*", "node()*", false)]
    public async Task Sequence_CombinesTheOccurrenceWithTheItemType(string sub, string super, bool expected) =>
        await Assert.That(Parse(sub).IsSubtypeOf(Parse(super))).IsEqualTo(expected);

    [Test]
    public async Task IsSubtypeOf_WithNull_Throws() =>
        await Assert.That(() => Parse("item()*").IsSubtypeOf(null!)).Throws<System.ArgumentNullException>();
}
