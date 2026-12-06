namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Names the static types that the table-driven tests use, so a row of a table reads as the type it tests.</summary>
internal static class StaticTypeCatalog
{
    private static readonly XPathQName A = new(string.Empty, "a");
    private static readonly XPathQName B = new(string.Empty, "b");

    /// <summary>Gets the static type of the atomic built-in type with the given local name, exactly one item.</summary>
    public static StaticType Atomic(string localName, StaticOccurrence occurrence = StaticOccurrence.ExactlyOne) =>
        StaticType.Of(StaticItemType.Atomic(XdmTypes.Get(localName)), occurrence);

    public static StaticType One(StaticItemType item) => StaticType.Of(item, StaticOccurrence.ExactlyOne);

    public static StaticType Parse(string name) =>
        name switch
        {
            "empty-sequence()" => StaticType.Empty,
            "item()*" => StaticType.AnyItems,
            _ => ParseOccurrence(name),
        };

    private static StaticType ParseOccurrence(string name)
    {
        // A function type whose result is optional ends with the indicator as part of its own name.
        if (Items.TryGetValue(name, out var whole))
        {
            return StaticType.Of(whole, StaticOccurrence.ExactlyOne);
        }

        var last = name[^1];
        var occurrence = last switch
        {
            '?' => StaticOccurrence.ZeroOrOne,
            '*' => StaticOccurrence.ZeroOrMore,
            '+' => StaticOccurrence.OneOrMore,
            _ => StaticOccurrence.ExactlyOne,
        };
        var item = occurrence == StaticOccurrence.ExactlyOne ? name : name[..^1];
        return StaticType.Of(Items[item], occurrence);
    }

    public static readonly IReadOnlyDictionary<string, StaticItemType> Items = new Dictionary<string, StaticItemType>(
        StringComparer.Ordinal
    )
    {
        ["item()"] = StaticItemType.Item,
        ["node()"] = StaticItemType.AnyNode,
        ["element(*)"] = StaticItemType.Element(),
        ["element(a)"] = StaticItemType.Element(A),
        ["element(b)"] = StaticItemType.Element(B),
        ["element(a,xs:integer)"] = StaticItemType.Element(A, XdmTypes.Get("integer")),
        ["element(a,xs:decimal)"] = StaticItemType.Element(A, XdmTypes.Get("decimal")),
        ["element(a,xs:string)"] = StaticItemType.Element(A, XdmTypes.Get("string")),
        ["attribute(a,xs:string)"] = StaticItemType.Attribute(A, XdmTypes.Get("string")),
        ["map(xs:integer, xs:string)"] = StaticItemType.Map(XdmTypes.Get("integer"), Atomic("string")),
        ["attribute(*)"] = StaticItemType.Attribute(),
        ["attribute(a)"] = StaticItemType.Attribute(A),
        ["attribute(a,xs:integer)"] = StaticItemType.Attribute(A, XdmTypes.Get("integer")),
        ["text()"] = StaticItemType.Text,
        ["comment()"] = StaticItemType.Comment,
        ["namespace-node()"] = StaticItemType.NamespaceNode,
        ["processing-instruction()"] = StaticItemType.ProcessingInstruction(),
        ["processing-instruction(x)"] = StaticItemType.ProcessingInstruction("x"),
        ["processing-instruction(y)"] = StaticItemType.ProcessingInstruction("y"),
        ["document-node()"] = StaticItemType.Document(),
        ["document-node(element(*))"] = StaticItemType.Document(StaticItemType.Element()),
        ["document-node(element(a))"] = StaticItemType.Document(StaticItemType.Element(A)),
        ["document-node(element(b))"] = StaticItemType.Document(StaticItemType.Element(B)),
        ["function(*)"] = StaticItemType.AnyFunction,
        ["function(xs:integer) as xs:string"] = Fn("integer", "string"),
        ["function(xs:decimal) as xs:string"] = Fn("decimal", "string"),
        ["function(xs:integer) as xs:integer"] = Fn("integer", "integer"),
        ["function(xs:integer) as xs:decimal"] = Fn("integer", "decimal"),
        ["function(xs:string) as xs:integer?"] = StaticItemType.Function(
            [Atomic("string")],
            Atomic("integer", StaticOccurrence.ZeroOrOne)
        ),
        ["function(xs:anyAtomicType) as xs:integer?"] = StaticItemType.Function(
            [Atomic("anyAtomicType")],
            Atomic("integer", StaticOccurrence.ZeroOrOne)
        ),
        ["function(xs:anyAtomicType) as xs:integer"] = StaticItemType.Function(
            [Atomic("anyAtomicType")],
            Atomic("integer")
        ),
        ["function(xs:integer, xs:integer) as xs:string"] = StaticItemType.Function(
            [Atomic("integer"), Atomic("integer")],
            Atomic("string")
        ),
        ["map(*)"] = StaticItemType.AnyMap,
        ["map(xs:string, xs:integer)"] = StaticItemType.Map(XdmTypes.Get("string"), Atomic("integer")),
        ["map(xs:string, xs:decimal)"] = StaticItemType.Map(XdmTypes.Get("string"), Atomic("decimal")),
        ["map(xs:string, item()*)"] = StaticItemType.Map(XdmTypes.Get("string"), StaticType.AnyItems),
        ["map(xs:integer, item()*)"] = StaticItemType.Map(XdmTypes.Get("integer"), StaticType.AnyItems),
        ["map(xs:anyAtomicType, item()*)"] = StaticItemType.Map(XdmTypes.Get("anyAtomicType"), StaticType.AnyItems),
        ["array(*)"] = StaticItemType.AnyArray,
        ["array(xs:integer)"] = StaticItemType.Array(Atomic("integer")),
        ["array(xs:decimal)"] = StaticItemType.Array(Atomic("decimal")),
        ["array(item()*)"] = StaticItemType.Array(StaticType.AnyItems),
    };

    private static StaticItemType Fn(string parameter, string result) =>
        StaticItemType.Function([Atomic(parameter)], Atomic(result));
}
