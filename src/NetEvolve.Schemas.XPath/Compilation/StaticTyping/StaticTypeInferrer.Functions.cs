namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <content>
/// Function calls, maps, arrays, lookups, arrows, and function items (design #2334, work package 7).
/// </content>
/// <remarks>
/// <para>
/// A call is checked with the function conversion rules (XPath 3.1, 3.1.5.2) against the static signature: an argument is atomized when
/// the parameter is atomic, and it must have at least one item type that is a subtype of the parameter type, promotes to it, or is cast
/// to it (<c>xs:untypedAtomic</c>); an empty argument needs a parameter that allows the empty sequence. Nothing else is rejected: a wider
/// argument type (<c>item()</c>, <c>xs:anyAtomicType</c>) and an occurrence above one pass, and the dynamic check stays.
/// </para>
/// <para>
/// Limitation: the body of an inline function is not entered, because its parameters are not bound in the environment; the function type
/// comes from the declared parameter and return types, and <c>item()*</c> stands for a missing declaration. The static context declares
/// no focus type, so the context item stays <c>item()</c>; a host requirement does not narrow it yet.
/// </para>
/// </remarks>
internal sealed partial class StaticTypeInferrer
{
    /// <inheritdoc />
    public override StaticType? VisitFunctionCall(FunctionCall node)
    {
        var (locations, types) = InferArguments(node.Arguments, null);
        return InferCall(node.Name, locations, types);
    }

    /// <inheritdoc />
    public override StaticType? VisitArrowExpression(ArrowExpression node)
    {
        var (locations, types) = InferArguments(node.Arguments, node.Operand);
        if (node.Target is QualifiedName name)
        {
            return InferCall(name, locations, types);
        }

        return node.Target is Expression function
            ? InferDynamicCall(node.Location, Infer(function), locations, types)
            : StaticType.AnyItems;
    }

    /// <inheritdoc />
    public override StaticType? VisitDynamicFunctionCall(DynamicFunctionCall node)
    {
        var function = Infer(node.Function);
        var (locations, types) = InferArguments(node.Arguments, null);
        return InferDynamicCall(node.Location, function, locations, types);
    }

    /// <inheritdoc />
    public override StaticType? VisitNamedFunctionReference(NamedFunctionReference node)
    {
        if (_environment.ResolveFunction(node.Name, node.Arity) is not { } function)
        {
            return StaticType.Of(StaticItemType.AnyFunction, StaticOccurrence.ExactlyOne);
        }

        var signature = NamedFunction.SignatureOf(function, node.Arity);
        var parameters = new StaticType[node.Arity];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = signature.Parameter(i).ToStaticType();
        }

        return StaticType.Of(
            StaticItemType.Function(parameters, signature.Result.ToStaticType()),
            StaticOccurrence.ExactlyOne
        );
    }

    /// <inheritdoc />
    public override StaticType? VisitInlineFunctionExpression(InlineFunctionExpression node)
    {
        var parameters = new StaticType[node.Parameters.Count];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = node.Parameters[i].Type is { } declared
                ? _environment.Convert(declared)
                : StaticType.AnyItems;
        }

        var result = node.ReturnType is { } returned ? _environment.Convert(returned) : StaticType.AnyItems;
        return StaticType.Of(StaticItemType.Function(parameters, result), StaticOccurrence.ExactlyOne);
    }

    /// <inheritdoc />
    public override StaticType? VisitMapConstructor(MapConstructor node)
    {
        XdmTypeId? key = null;
        StaticType? value = null;
        foreach (var entry in node.Entries)
        {
            var keyTypes = Atomize(Infer(entry.Key));
            if (keyTypes.Alternatives.Count == 0)
            {
                throw TypeError(entry.Key.Location);
            }

            foreach (var alternative in keyTypes.Alternatives)
            {
                key = key is null || key == alternative.AtomicType ? alternative.AtomicType : AnyAtomic;
            }

            var entryValue = Infer(entry.Value);
            value = value is null ? entryValue : value.Union(entryValue);
        }

        return key is { } keyType
            ? StaticType.Of(StaticItemType.Map(keyType, value!), StaticOccurrence.ExactlyOne)
            : StaticType.Of(StaticItemType.AnyMap, StaticOccurrence.ExactlyOne);
    }

    /// <inheritdoc />
    public override StaticType? VisitSquareArrayConstructor(SquareArrayConstructor node)
    {
        StaticType? member = null;
        foreach (var expression in node.Members)
        {
            var type = Infer(expression);
            member = member is null ? type : member.Union(type);
        }

        return StaticType.Of(
            member is null ? StaticItemType.AnyArray : StaticItemType.Array(member),
            StaticOccurrence.ExactlyOne
        );
    }

    /// <inheritdoc />
    public override StaticType? VisitCurlyArrayConstructor(CurlyArrayConstructor node)
    {
        var content = node.Content is null ? StaticType.Empty : Infer(node.Content);
        return StaticType.Of(
            content.Alternatives.Count == 0 ? StaticItemType.AnyArray : StaticItemType.Array(content.Prime()),
            StaticOccurrence.ExactlyOne
        );
    }

    /// <inheritdoc />
    public override StaticType? VisitLookupExpression(LookupExpression node)
    {
        var operand = node.Operand is null
            ? StaticType.Of(StaticItemType.Item, StaticOccurrence.ExactlyOne)
            : Infer(node.Operand);
        var key = node.Key is null ? null : Infer(node.Key);
        if (operand.Alternatives.Count == 0)
        {
            return StaticType.Empty;
        }

        // An array takes an integer key only; a name or a key of another atomic type cannot succeed on it.
        var arrayKey = node.KeyKind != LookupKeyKind.Name && (key is null || AcceptsKey(key));
        StaticType? result = null;
        foreach (var alternative in operand.Alternatives)
        {
            StaticType? members;
            switch (alternative.Kind)
            {
                case StaticItemKind.Map:
                    members = alternative.Result ?? StaticType.AnyItems;
                    break;
                case StaticItemKind.Array when arrayKey:
                    members = alternative.Result ?? StaticType.AnyItems;
                    break;
                case StaticItemKind.Item or StaticItemKind.Function:
                    members = StaticType.AnyItems;
                    break;
                default:
                    continue;
            }

            var many = members.Quantify(StaticOccurrence.ZeroOrMore);
            result = result is null ? many : result.Union(many);
        }

        return result ?? throw TypeError(node.Location);
    }

    private static bool AcceptsKey(StaticType key)
    {
        var atoms = Atomize(key);
        return atoms.Alternatives.Count == 0 || AcceptsInteger(atoms);
    }

    // The argument locations and types; a null type is an argument placeholder. The operand of an arrow comes first.
    private (SourceSpan[] Locations, StaticType?[] Types) InferArguments(
        IReadOnlyList<Expression> arguments,
        Expression? operand
    )
    {
        var offset = operand is null ? 0 : 1;
        var locations = new SourceSpan[arguments.Count + offset];
        var types = new StaticType?[locations.Length];
        if (operand is not null)
        {
            locations[0] = operand.Location;
            types[0] = Infer(operand);
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            locations[i + offset] = arguments[i].Location;
            types[i + offset] = arguments[i] is ArgumentPlaceholder ? null : Infer(arguments[i]);
        }

        return (locations, types);
    }

    private StaticType InferCall(QualifiedName name, SourceSpan[] locations, StaticType?[] types)
    {
        if (_environment.ResolveFunction(name, types.Length) is not { } function)
        {
            return StaticType.AnyItems;
        }

        var signature = NamedFunction.SignatureOf(function, types.Length);
        List<StaticType>? open = null;
        for (var i = 0; i < types.Length; i++)
        {
            var expected = signature.Parameter(i).ToStaticType();
            if (types[i] is not { } argument)
            {
                (open ??= []).Add(expected);
            }
            else if (!CanConvert(argument, expected))
            {
                throw TypeError(locations[i]);
            }
        }

        var result = signature.Result.ToStaticType();
        return open is null
            ? result
            : StaticType.Of(StaticItemType.Function(open, result), StaticOccurrence.ExactlyOne);
    }

    private static StaticType InferDynamicCall(
        SourceSpan whole,
        StaticType function,
        SourceSpan[] locations,
        StaticType?[] types
    )
    {
        var arity = types.Length;
        StaticType? result = null;
        StaticItemType? typed = null;
        var callable = 0;
        foreach (var alternative in function.Alternatives)
        {
            StaticType type;
            switch (alternative.Kind)
            {
                case StaticItemKind.Function when alternative.Parameters is { } parameters:
                    if (parameters.Count != arity)
                    {
                        continue;
                    }

                    typed = alternative;
                    type = alternative.Result!;
                    break;
                case StaticItemKind.Map when arity == 1:
                    // A map is a function from a key to its value or the empty sequence (XPath 3.1, 2.1.6).
                    type = (alternative.Result ?? StaticType.AnyItems).Quantify(
                        StaticOccurrences.Union(
                            (alternative.Result ?? StaticType.AnyItems).Quantifier,
                            StaticOccurrence.ZeroOrOne
                        )
                    );
                    break;
                case StaticItemKind.Array when arity == 1:
                    type = alternative.Result ?? StaticType.AnyItems;
                    break;
                case StaticItemKind.Function or StaticItemKind.Item:
                    type = StaticType.AnyItems;
                    break;
                default:
                    continue;
            }

            callable++;
            result = result is null ? type : result.Union(type);
        }

        // The function operand is one function item; an empty operand, an atomic value, a node, or a function of another arity cannot succeed.
        if (callable == 0)
        {
            throw TypeError(whole);
        }

        if (callable == 1 && typed is not null)
        {
            for (var i = 0; i < arity; i++)
            {
                if (types[i] is { } argument && !CanConvert(argument, typed.Parameters![i]))
                {
                    throw TypeError(locations[i]);
                }
            }
        }

        return Array.IndexOf(types, null) >= 0
            ? StaticType.Of(StaticItemType.AnyFunction, StaticOccurrence.ExactlyOne)
            : result!;
    }

    // The function conversion rules (XPath 3.1, 3.1.5.2) as far as they decide statically that no value of the argument type can be accepted.
    private static bool CanConvert(StaticType argument, StaticType expected)
    {
        if (argument.Alternatives.Count == 0)
        {
            return AllowsEmpty(expected);
        }

        if (expected.Alternatives.Count == 0)
        {
            return AllowsEmpty(argument);
        }

        var atomic = true;
        foreach (var alternative in expected.Alternatives)
        {
            atomic &= alternative.Kind == StaticItemKind.Atomic;
        }

        foreach (var given in (atomic ? Atomize(argument) : argument).Alternatives)
        {
            foreach (var wanted in expected.Alternatives)
            {
                if (ItemConverts(given, wanted))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // A wider given type may hold a value of the wanted type; an untyped atomic value is cast; maps and arrays are function items.
    private static bool ItemConverts(StaticItemType given, StaticItemType wanted) =>
        given.IsSubtypeOrPromotable(wanted)
        || wanted.IsSubtypeOf(given)
        || (given.Kind == StaticItemKind.Atomic && given.AtomicType == XdmTypeId.UntypedAtomic)
        || (IsFunctionItem(given) && IsFunctionItem(wanted));

    private static bool IsFunctionItem(StaticItemType item) =>
        item.Kind is StaticItemKind.Function or StaticItemKind.Map or StaticItemKind.Array;

    private static XPathException TypeError(SourceSpan location) =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
}
