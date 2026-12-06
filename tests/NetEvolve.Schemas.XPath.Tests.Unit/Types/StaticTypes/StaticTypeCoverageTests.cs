namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static StaticTypeCatalog;

/// <summary>The text of the static types, the value equality of every item kind, the guards of the factories, and the disjointness that the intersection decides.</summary>
internal sealed class StaticTypeCoverageTests
{
    private static readonly XPathQName Ns = new("urn:p", "e");

    [Test]
    [Arguments("item()*", "item()*")]
    [Arguments("empty-sequence()", "empty-sequence()")]
    [Arguments("element(a,xs:integer)+", "element(a,xs:integer)+")]
    [Arguments("attribute(a)?", "attribute(a)?")]
    [Arguments("processing-instruction(x)", "processing-instruction(x)")]
    [Arguments("document-node(element(a))", "document-node(element(a))")]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer) as xs:string")]
    [Arguments("function(*)", "function(*)")]
    [Arguments("map(xs:string, xs:integer)", "map(xs:string, xs:integer)")]
    [Arguments("map(*)", "map(*)")]
    [Arguments("array(xs:integer)*", "array(xs:integer)*")]
    [Arguments("array(*)", "array(*)")]
    [Arguments("namespace-node()", "namespace-node()")]
    [Arguments("comment()", "comment()")]
    [Arguments("text()", "text()")]
    [Arguments("node()", "node()")]
    public async Task ToString_WritesTheTypeInXPathSyntax(string type, string expected) =>
        await Assert.That(Parse(type).ToString()).IsEqualTo(expected);

    [Test]
    public async Task ToString_WritesAChoiceAndANamespaceName()
    {
        var choice = Atomic("integer").Union(Atomic("string", StaticOccurrence.ZeroOrOne));

        await Assert.That(choice.ToString()).IsEqualTo("(xs:integer|xs:string)?");
        await Assert.That(One(StaticItemType.Element(Ns)).ToString()).IsEqualTo("element(Q{urn:p}e)");
        await Assert.That(One(StaticItemType.Document()).ToString()).IsEqualTo("document-node()");
        await Assert.That(One(StaticItemType.ProcessingInstruction()).ToString()).IsEqualTo("processing-instruction()");
    }

    [Test]
    [Arguments("element(a)", "element(b)")]
    [Arguments("element(a)", "element(a,xs:integer)")]
    [Arguments("attribute(a)", "attribute(*)")]
    [Arguments("processing-instruction(x)", "processing-instruction(y)")]
    [Arguments("processing-instruction(x)", "processing-instruction()")]
    [Arguments("document-node(element(a))", "document-node(element(b))")]
    [Arguments("document-node(element(a))", "document-node()")]
    [Arguments("function(xs:integer) as xs:string", "function(*)")]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer, xs:integer) as xs:string")]
    [Arguments("function(xs:integer) as xs:string", "function(xs:integer) as xs:integer")]
    [Arguments("map(xs:string, xs:integer)", "map(xs:string, xs:decimal)")]
    [Arguments("map(xs:string, xs:integer)", "map(*)")]
    [Arguments("array(xs:integer)", "array(xs:decimal)")]
    [Arguments("array(xs:integer)", "array(*)")]
    [Arguments("text()", "comment()")]
    [Arguments("xs:integer", "xs:string")]
    public async Task Equality_DistinguishesTheShapesOfTheItemTypes(string left, string right)
    {
        var first = Parse(left.StartsWith("xs:", StringComparison.Ordinal) ? "item()" : left);
        var second = Parse(right.StartsWith("xs:", StringComparison.Ordinal) ? "item()" : right);
        var a = left.StartsWith("xs:", StringComparison.Ordinal) ? Atomic(left[3..]) : first;
        var b = right.StartsWith("xs:", StringComparison.Ordinal) ? Atomic(right[3..]) : second;

        await Assert.That(a.Equals(b)).IsFalse();
        await Assert.That(a.Equals((object)b)).IsFalse();
        await Assert.That(a.Equals(a)).IsTrue();
        await Assert.That(a.Equals(null)).IsFalse();
        object text = "text";
        await Assert.That(object.Equals(a, text)).IsFalse();
    }

    [Test]
    public async Task Equality_OfIndependentlyBuiltTypes_IsByValue()
    {
        var left = StaticItemType.Function([Atomic("integer")], Atomic("string"));
        var right = StaticItemType.Function([Atomic("integer")], Atomic("string"));

        await Assert.That(left).IsEqualTo(right);
        await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
        await Assert
            .That(StaticItemType.Document(StaticItemType.Element(Ns)))
            .IsEqualTo(StaticItemType.Document(StaticItemType.Element(Ns)));
        await Assert
            .That(StaticItemType.ProcessingInstruction("x").GetHashCode())
            .IsEqualTo(StaticItemType.ProcessingInstruction("x").GetHashCode());
        await Assert.That(StaticItemType.Function([], StaticType.AnyItems)).IsNotEqualTo(StaticItemType.AnyFunction);
        await Assert.That(StaticType.Empty.Equals(null)).IsFalse();
    }

    [Test]
    public async Task Equality_OfFunctionsWithDifferentParameters_IsFalse()
    {
        var result = Atomic("string");
        var integer = Atomic("integer");

        await Assert
            .That(StaticItemType.Function([integer], result))
            .IsNotEqualTo(StaticItemType.Function([result], result));
        await Assert
            .That(StaticItemType.Function([integer, result], result))
            .IsNotEqualTo(StaticItemType.Function([integer, integer], result));
    }

    [Test]
    public async Task IsSubtypeOrPromotable_WithANonAtomicSide_IsFalse()
    {
        var integer = Atomic("integer").Alternatives[0];

        await Assert.That(StaticItemType.Element(Ns).IsSubtypeOrPromotable(integer)).IsFalse();
        await Assert.That(StaticItemType.Text.IsSubtypeOrPromotable(integer)).IsFalse();
        await Assert.That(integer.IsSubtypeOrPromotable(StaticItemType.Element(Ns))).IsFalse();
    }

    [Test]
    public async Task Factories_RejectWhatIsNotValid()
    {
        await Assert.That(() => StaticItemType.Atomic(XdmTypes.Get("anyType"))).Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => StaticItemType.Map(XdmTypes.Get("anyType"), StaticType.AnyItems))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => StaticItemType.Document(StaticItemType.Text)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => StaticItemType.Function([null!], StaticType.AnyItems)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Item.IsSubtypeOf(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Item.IsSubtypeOrPromotable(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticType.Empty.IsSubtypeOrPromotable(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Parameters_AreACopyOfTheInput()
    {
        var parameters = new[] { Atomic("integer") };
        var function = StaticItemType.Function(parameters, StaticType.AnyItems);
        parameters[0] = Atomic("string");

        await Assert.That(function.Parameters![0]).IsEqualTo(Atomic("integer"));
        await Assert.That(StaticItemType.AnyMap.Parameters).IsNull();
    }

    [Test]
    [Arguments("processing-instruction(x)", "processing-instruction(y)", 0)]
    [Arguments("document-node(element(a))", "document-node(element(b))", 0)]
    [Arguments("document-node(element(a))", "document-node(element(*))", 1)]
    [Arguments("element(a,xs:integer)", "element(a,xs:string)", 0)]
    [Arguments("element(a,xs:integer)", "element(b)", 0)]
    [Arguments("attribute(a,xs:integer)", "attribute(a,xs:string)", 0)]
    [Arguments("map(*)", "array(*)", 0)]
    [Arguments("array(*)", "function(xs:integer) as xs:string", 1)]
    [Arguments("map(xs:string, xs:integer)", "map(xs:integer, xs:string)", 1)]
    [Arguments("function(xs:integer) as xs:string", "map(*)", 1)]
    [Arguments("function(xs:integer) as xs:string", "text()", 0)]
    public async Task Intersect_DecidesDisjointKinds_AndKeepsTheLeftWhenUndecided(string left, string right, int kept)
    {
        var intersection = ItemOf(left).Intersect(ItemOf(right));

        await Assert.That(intersection.Alternatives.Count).IsEqualTo(kept);
    }

    [Test]
    public async Task IsSubtypeOf_OfAnnotatedNodes_UsesTheDerivationOfTheAnnotation()
    {
        var anyType = StaticItemType.Element(Ns, XdmTypes.Get("anyType"));

        await Assert.That(StaticItemType.Element(Ns).IsSubtypeOf(anyType)).IsTrue();
        await Assert.That(StaticItemType.Element(Ns, XdmTypes.Get("integer")).IsSubtypeOf(anyType)).IsTrue();
        await Assert
            .That(StaticItemType.Element(Ns).IsSubtypeOf(StaticItemType.Element(Ns, XdmTypes.Get("integer"))))
            .IsFalse();
        await Assert.That(StaticItemType.Document().IsSubtypeOf(StaticItemType.AnyNode)).IsTrue();
        await Assert.That(StaticItemType.AnyNode.IsSubtypeOf(StaticItemType.Text)).IsFalse();
        await Assert.That(StaticItemType.Item.IsSubtypeOf(StaticItemType.AnyNode)).IsFalse();
        await Assert.That(StaticItemType.Text.IsSubtypeOf(StaticItemType.Comment)).IsFalse();
    }

    private static StaticType ItemOf(string name) => Parse(name);
}
