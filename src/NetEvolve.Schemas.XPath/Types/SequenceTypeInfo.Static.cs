namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <content>The conversion of a bound sequence type to the static type of the typing pass.</content>
internal sealed partial class SequenceTypeInfo
{
    /// <summary>Converts this sequence type to a static type.</summary>
    /// <returns>
    /// The static type. Pessimistic: a node test keeps its kind and loses its names, and a sequence type that the binding could not read
    /// precisely (a function parameter with a matcher) is <c>item()*</c>.
    /// </returns>
    internal StaticType ToStaticType()
    {
        if (_emptySequence)
        {
            return StaticType.Empty;
        }

        var occurrence = Occurrence switch
        {
            Occurrence.ZeroOrOne => StaticOccurrence.ZeroOrOne,
            Occurrence.ZeroOrMore => StaticOccurrence.ZeroOrMore,
            Occurrence.OneOrMore => StaticOccurrence.OneOrMore,
            _ => StaticOccurrence.ExactlyOne,
        };
        if (_kind == ItemKind.Numeric)
        {
            return StaticType
                .Of(StaticItemType.Atomic(XdmTypeId.XsDecimal), occurrence)
                .Union(StaticType.Of(StaticItemType.Atomic(XdmTypeId.XsFloat), occurrence))
                .Union(StaticType.Of(StaticItemType.Atomic(XdmTypeId.XsDouble), occurrence));
        }

        if (_kind == ItemKind.Choice && _alternatives is { Length: > 0 })
        {
            // A choice item type (XPath 4.0) is the union of its alternatives.
            StaticType? choice = null;
            foreach (var alternative in _alternatives)
            {
                var one = alternative.ToStaticType();
                choice = choice is null ? one : choice.Union(one);
            }

            return choice!.Quantify(occurrence);
        }

        return StaticType.Of(ToStaticItem(), occurrence);
    }

    private StaticItemType ToStaticItem()
    {
        switch (_kind)
        {
            case ItemKind.Atomic:
                return StaticItemType.Atomic(_atomic);
            case ItemKind.Node:
                return NodeItem(_node);
            case ItemKind.Function:
                if (Function is null)
                {
                    return StaticItemType.AnyFunction;
                }

                var parameters = new StaticType[Function.Arity];
                for (var i = 0; i < parameters.Length; i++)
                {
                    parameters[i] = Function.Parameter(i).ToStaticType();
                }

                return StaticItemType.Function(parameters, Function.Result.ToStaticType());
            case ItemKind.Map:
                // A key type that is not a single atomic type is widened to xs:anyAtomicType.
                return _memberType is null
                    ? StaticItemType.AnyMap
                    : StaticItemType.Map(
                        _keys is { Length: 1 } && _keys[0]._kind == ItemKind.Atomic ? _keys[0]._atomic : AnyAtomic,
                        _memberType.ToStaticType()
                    );
            case ItemKind.Array:
                return _memberType is null ? StaticItemType.AnyArray : StaticItemType.Array(_memberType.ToStaticType());
            default:
                return StaticItemType.Item;
        }
    }

    // The key of a node test is its kind with the names, see NodeKey; the static item type keeps the kind only.
    private static StaticItemType NodeItem(string? key)
    {
        if (key is null)
        {
            return StaticItemType.AnyNode;
        }

        if (key.StartsWith("element(", StringComparison.Ordinal))
        {
            return StaticItemType.Element();
        }

        if (key.StartsWith("attribute(", StringComparison.Ordinal))
        {
            return StaticItemType.Attribute();
        }

        if (key.StartsWith("document-node(", StringComparison.Ordinal))
        {
            return StaticItemType.Document();
        }

        if (key.StartsWith("processing-instruction(", StringComparison.Ordinal))
        {
            return StaticItemType.ProcessingInstruction();
        }

        return key switch
        {
            "TextTest()" => StaticItemType.Text,
            "CommentTest()" => StaticItemType.Comment,
            "NamespaceNodeTest()" => StaticItemType.NamespaceNode,
            _ => StaticItemType.AnyNode,
        };
    }
}
