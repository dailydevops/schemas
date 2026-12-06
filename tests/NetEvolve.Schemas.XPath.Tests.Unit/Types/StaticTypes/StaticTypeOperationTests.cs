namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using static StaticTypeCatalog;

/// <summary><c>prime</c>, <c>quantifier</c>, union, intersection, and concatenation of sequence types (Formal Semantics, 3.3), and the size cap of a union.</summary>
internal sealed class StaticTypeOperationTests
{
    [Test]
    [Arguments("element(a)*", "element(a)")]
    [Arguments("element(a)?", "element(a)")]
    [Arguments("element(a)+", "element(a)")]
    [Arguments("element(a)", "element(a)")]
    [Arguments("item()*", "item()")]
    [Arguments("empty-sequence()", "empty-sequence()")]
    public async Task Prime_IsTheItemTypeWithExactlyOneItem(string type, string expected) =>
        await Assert.That(Parse(type).Prime()).IsEqualTo(Parse(expected));

    [Test]
    [Arguments("empty-sequence()", StaticOccurrence.Zero)]
    [Arguments("element(a)?", StaticOccurrence.ZeroOrOne)]
    [Arguments("element(a)", StaticOccurrence.ExactlyOne)]
    [Arguments("element(a)*", StaticOccurrence.ZeroOrMore)]
    [Arguments("element(a)+", StaticOccurrence.OneOrMore)]
    [Arguments("item()*", StaticOccurrence.ZeroOrMore)]
    public async Task Quantifier_IsTheOccurrence(string type, StaticOccurrence expected) =>
        await Assert.That(Parse(type).Quantifier).IsEqualTo(expected);

    [Test]
    public async Task Quantify_ReplacesTheOccurrenceAndKeepsTheItemType()
    {
        await Assert.That(Parse("element(a)").Quantify(StaticOccurrence.OneOrMore)).IsEqualTo(Parse("element(a)+"));
        await Assert.That(Parse("element(a)*").Quantify(StaticOccurrence.Zero)).IsEqualTo(StaticType.Empty);
        await Assert.That(StaticType.Empty.Quantify(StaticOccurrence.ExactlyOne)).IsEqualTo(StaticType.Empty);
    }

    [Test]
    public async Task Of_WithZeroOccurrence_IsTheEmptySequence() =>
        await Assert.That(StaticType.Of(StaticItemType.Text, StaticOccurrence.Zero)).IsEqualTo(StaticType.Empty);

    [Test]
    public async Task Constants_HaveTheirOccurrence()
    {
        await Assert.That(StaticType.Empty.Quantifier).IsEqualTo(StaticOccurrence.Zero);
        await Assert.That(StaticType.AnyItems.Quantifier).IsEqualTo(StaticOccurrence.ZeroOrMore);
        await Assert.That(StaticType.AnyItems.Alternatives.Count).IsEqualTo(1);
        await Assert.That(StaticType.Empty.Alternatives.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("xs:integer", "xs:string", "xs:integer|xs:string", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:integer", "xs:integer", "xs:integer", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:integer", "xs:decimal", "xs:decimal", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:decimal", "xs:integer", "xs:decimal", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:integer?", "xs:string", "xs:integer|xs:string", StaticOccurrence.ZeroOrOne)]
    [Arguments("xs:integer+", "xs:string", "xs:integer|xs:string", StaticOccurrence.OneOrMore)]
    [Arguments("xs:integer+", "xs:string?", "xs:integer|xs:string", StaticOccurrence.ZeroOrMore)]
    [Arguments("element(a)", "element(*)", "element(*)", StaticOccurrence.ExactlyOne)]
    [Arguments("element(a)", "element(b)", "element(a)|element(b)", StaticOccurrence.ExactlyOne)]
    [Arguments("element(a)", "text()", "element(a)|text()", StaticOccurrence.ExactlyOne)]
    [Arguments("element(a)", "node()", "node()", StaticOccurrence.ExactlyOne)]
    [Arguments("empty-sequence()", "xs:integer", "xs:integer", StaticOccurrence.ZeroOrOne)]
    [Arguments("xs:integer", "empty-sequence()", "xs:integer", StaticOccurrence.ZeroOrOne)]
    [Arguments("empty-sequence()", "xs:integer+", "xs:integer", StaticOccurrence.ZeroOrMore)]
    [Arguments("empty-sequence()", "empty-sequence()", "", StaticOccurrence.Zero)]
    [Arguments("item()*", "xs:integer", "item()", StaticOccurrence.ZeroOrMore)]
    public async Task Union_IsTheLeastUpperBoundOfItemsAndOccurrence(
        string left,
        string right,
        string alternatives,
        StaticOccurrence occurrence
    )
    {
        var union = Combine(left).Union(Combine(right));

        await Assert.That(Names(union)).IsEqualTo(alternatives);
        await Assert.That(union.Quantifier).IsEqualTo(occurrence);
    }

    [Test]
    public async Task Union_IsCommutativeAndIdempotent()
    {
        var left = Parse("element(a)?");
        var right = Parse("text()+");

        await Assert.That(left.Union(right)).IsEqualTo(right.Union(left));
        await Assert.That(left.Union(left)).IsEqualTo(left);
    }

    [Test]
    public async Task Union_OfEverySequenceType_IsASupertypeOfBothOperands()
    {
        var left = Parse("element(a)?");
        var right = Parse("text()+");
        var union = left.Union(right);

        await Assert.That(left.IsSubtypeOf(union)).IsTrue();
        await Assert.That(right.IsSubtypeOf(union)).IsTrue();
        await Assert.That(union.IsSubtypeOf(left)).IsFalse();
    }

    [Test]
    [Arguments("xs:integer*", "xs:decimal+", "xs:integer", StaticOccurrence.OneOrMore)]
    [Arguments("xs:integer", "xs:integer?", "xs:integer", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:integer", "xs:string", "", StaticOccurrence.Zero)]
    [Arguments("xs:integer*", "xs:string*", "", StaticOccurrence.Zero)]
    [Arguments("element(a)?", "element(*)*", "element(a)", StaticOccurrence.ZeroOrOne)]
    [Arguments("node()*", "element(a)*", "element(a)", StaticOccurrence.ZeroOrMore)]
    [Arguments("element(a)", "element(b)", "", StaticOccurrence.Zero)]
    [Arguments("element(a)", "text()", "", StaticOccurrence.Zero)]
    [Arguments("item()*", "element(a)+", "element(a)", StaticOccurrence.OneOrMore)]
    [Arguments("empty-sequence()", "xs:integer*", "", StaticOccurrence.Zero)]
    [Arguments("empty-sequence()", "xs:integer", "", StaticOccurrence.Zero)]
    [Arguments("xs:integer", "xs:integer*", "xs:integer", StaticOccurrence.ExactlyOne)]
    [Arguments("xs:integer+", "xs:integer?", "xs:integer", StaticOccurrence.ExactlyOne)]
    public async Task Intersect_KeepsWhatBothTypesAllow(
        string left,
        string right,
        string alternatives,
        StaticOccurrence occurrence
    )
    {
        var intersection = Combine(left).Intersect(Combine(right));

        await Assert.That(Names(intersection)).IsEqualTo(alternatives);
        await Assert.That(intersection.Quantifier).IsEqualTo(occurrence);
    }

    [Test]
    public async Task Intersect_OfUnions_IntersectsEveryPairOfAlternatives()
    {
        var left = Combine("xs:integer").Union(Combine("xs:string"));
        var right = Combine("xs:decimal").Union(Combine("xs:boolean"));

        await Assert.That(Names(left.Intersect(right))).IsEqualTo("xs:integer");
    }

    [Test]
    public async Task Intersect_OfOverlappingUnrelatedFunctionTypes_KeepsTheLeftOperand()
    {
        var left = Parse("function(xs:integer) as xs:string");
        var right = Parse("function(xs:integer) as xs:integer");

        // Whether two function types overlap is not decided here; the left operand is the pessimistic answer.
        await Assert.That(left.Intersect(right)).IsEqualTo(left);
    }

    [Test]
    [Arguments("xs:integer", "xs:string*", "xs:integer|xs:string", StaticOccurrence.OneOrMore)]
    [Arguments("xs:integer", "xs:integer", "xs:integer", StaticOccurrence.OneOrMore)]
    [Arguments("empty-sequence()", "xs:integer?", "xs:integer", StaticOccurrence.ZeroOrOne)]
    [Arguments("xs:integer?", "empty-sequence()", "xs:integer", StaticOccurrence.ZeroOrOne)]
    [Arguments("empty-sequence()", "empty-sequence()", "", StaticOccurrence.Zero)]
    [Arguments("element(a)?", "element(b)?", "element(a)|element(b)", StaticOccurrence.ZeroOrMore)]
    [Arguments("element(a)+", "text()", "element(a)|text()", StaticOccurrence.OneOrMore)]
    public async Task Concat_AddsTheOccurrenceAndUnitesTheItems(
        string left,
        string right,
        string alternatives,
        StaticOccurrence occurrence
    )
    {
        var sequence = Combine(left).Concat(Combine(right));

        await Assert.That(Names(sequence)).IsEqualTo(alternatives);
        await Assert.That(sequence.Quantifier).IsEqualTo(occurrence);
    }

    [Test]
    public async Task Union_WithinTheCap_KeepsEveryAlternative()
    {
        var union = DistinctPrimitives(StaticType.MaxUnionAlternatives).Aggregate((left, right) => left.Union(right));

        await Assert.That(union.Alternatives.Count).IsEqualTo(StaticType.MaxUnionAlternatives);
    }

    [Test]
    public async Task Union_AboveTheCap_FallsBackToAnyItems()
    {
        var union = DistinctPrimitives(StaticType.MaxUnionAlternatives + 1)
            .Aggregate((left, right) => left.Union(right));

        await Assert.That(union).IsEqualTo(StaticType.AnyItems);
    }

    [Test]
    public async Task Concat_AboveTheCap_FallsBackToAnyItems()
    {
        var primitives = DistinctPrimitives(StaticType.MaxUnionAlternatives + 1);
        var sequence = primitives.Aggregate((left, right) => left.Concat(right));

        await Assert.That(sequence).IsEqualTo(StaticType.AnyItems);
    }

    [Test]
    public async Task Equality_IsByValue()
    {
        await Assert.That(Parse("element(a)*")).IsEqualTo(Parse("element(a)*"));
        await Assert.That(Parse("element(a)*").GetHashCode()).IsEqualTo(Parse("element(a)*").GetHashCode());
        await Assert.That(Parse("element(a)*")).IsNotEqualTo(Parse("element(a)+"));
        await Assert.That(Parse("element(a)*")).IsNotEqualTo(Parse("element(b)*"));
        await Assert.That(Parse("map(xs:string, xs:integer)")).IsEqualTo(Parse("map(xs:string, xs:integer)"));
        await Assert
            .That(Parse("function(xs:integer) as xs:string"))
            .IsNotEqualTo(Parse("function(xs:integer) as xs:integer"));
    }

    [Test]
    public async Task Operations_WithNull_Throw()
    {
        var type = Parse("item()*");

        await Assert.That(() => type.Union(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => type.Intersect(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => type.Concat(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticType.Of(null!, StaticOccurrence.ExactlyOne)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Function(null!, type)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Function([], null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Array(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StaticItemType.Map(XdmTypes.Get("string"), null!)).Throws<ArgumentNullException>();
    }

    // A name such as "xs:integer?" resolves against the atomic built-in types; any other name is a catalog name.
    private static StaticType Combine(string name)
    {
        if (name == "empty-sequence()")
        {
            return StaticType.Empty;
        }

        if (name.StartsWith("xs:", StringComparison.Ordinal))
        {
            var last = name[^1];
            var hasOccurrence = last is '?' or '*' or '+';
            var local = (hasOccurrence ? name[..^1] : name)[3..];
            var occurrence = last switch
            {
                '?' => StaticOccurrence.ZeroOrOne,
                '*' => StaticOccurrence.ZeroOrMore,
                '+' => StaticOccurrence.OneOrMore,
                _ => StaticOccurrence.ExactlyOne,
            };
            return Atomic(local, occurrence);
        }

        return Parse(name);
    }

    // The alternatives of a type, written by the name of each, in a stable order.
    private static string Names(StaticType type) =>
        string.Join(
            "|",
            type.Alternatives.Select(alternative => alternative.ToString())
                .OrderBy(name => name, StringComparer.Ordinal)
        );

    private static StaticType[] DistinctPrimitives(int count)
    {
        string[] names =
        [
            "string",
            "boolean",
            "decimal",
            "float",
            "double",
            "duration",
            "dateTime",
            "time",
            "date",
            "gYearMonth",
            "gYear",
            "gMonthDay",
            "gDay",
            "gMonth",
            "hexBinary",
            "base64Binary",
            "anyURI",
            "QName",
            "NOTATION",
        ];
        return names.Take(count).Select(name => Atomic(name)).ToArray();
    }
}
