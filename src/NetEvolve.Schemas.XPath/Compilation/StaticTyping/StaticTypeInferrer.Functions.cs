namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <content>
/// Function calls, maps, arrays, lookups, arrows, and function items (design #2334, work package 7).
/// </content>
/// <remarks>
/// <para>
/// A call is checked with the function conversion rules (XPath 3.1, 3.1.5.2) against the static signature: an argument is atomized when
/// the parameter is atomic, and every item type of it must be a subtype of the parameter type, promotes to it, or is cast
/// to it (<c>xs:untypedAtomic</c>); an empty argument needs a parameter that allows the empty sequence. A function item must also have a result
/// that fits the result type of the expected function type. Nothing else is rejected: a wider argument type (<c>item()</c>,
/// <c>xs:anyAtomicType</c>) and an occurrence above one pass, and the dynamic check stays.
/// </para>
/// <para>
/// Limitation: the body of an inline function is not entered, because its parameters are not bound in the environment; the function type
/// comes from the declared parameter and return types, and <c>item()*</c> stands for a missing declaration. The static context declares
/// no focus type, so the context item stays <c>item()</c>; a host requirement does not narrow it yet.
/// </para>
/// </remarks>
internal sealed partial class StaticTypeInferrer
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    /// <inheritdoc />
    public override StaticType? VisitFunctionCall(FunctionCall node)
    {
        // A keyword call is typed after its rewrite to a positional call, so the pessimistic type stands here.
        if (FunctionItemLowerings.HasKeyword(node.Arguments))
        {
            return StaticType.AnyItems;
        }

        var (locations, types) = InferArguments(node.Arguments, null);
        if (node.Arguments.Count == 0)
        {
            CheckImplicitContextArgument(node);
        }

        return InferCall(node.Name, locations, types, node.Arguments, null);
    }

    // XPath 4.0: a function that takes the context item when its first argument is omitted has that item checked against the first parameter,
    // and the branches of a conditional operand of the simple map that set the focus are checked one by one, as for an explicit argument.
    private void CheckImplicitContextArgument(FunctionCall node)
    {
        if (
            _environment.Context.Version != XPathVersion.V40
            || _environment.ResolveFunction(node.Name, 1) is not { } function
            || function.Name.NamespaceName != FunctionNamespace
            || !FunctionParameterNames.TryGet(function.Name.LocalName, out var names)
            || names.Length == 0
            || names[0].Default != "."
        )
        {
            return;
        }

        var expected = NamedFunction.SignatureOf(function, 1).Parameter(0).ToStaticType();
        if (!CanConvert(_context, expected) || !BranchesConvert(_contextSource, expected))
        {
            throw TypeError(node.Location);
        }
    }

    /// <inheritdoc />
    public override StaticType? VisitArrowExpression(ArrowExpression node)
    {
        if (FunctionItemLowerings.HasKeyword(node.Arguments))
        {
            return StaticType.AnyItems;
        }

        var (locations, types) = InferArguments(node.Arguments, node.Operand);
        if (node.Target is QualifiedName name)
        {
            return InferCall(name, locations, types, node.Arguments, node.Operand);
        }

        return node.Target is Expression function
            ? InferDynamicCall(node.Location, Infer(function), locations, types)
            : StaticType.AnyItems;
    }

    /// <inheritdoc />
    public override StaticType? VisitDynamicFunctionCall(DynamicFunctionCall node)
    {
        if (FunctionItemLowerings.HasKeyword(node.Arguments))
        {
            return StaticType.AnyItems;
        }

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
    public override StaticType? VisitMapConstructor(MapConstructor node)
    {
        XdmTypeId? key = null;
        StaticType? value = null;
        var merges = false;
        foreach (var entry in node.Entries)
        {
            if (entry.Key is null)
            {
                // The maps of the expression are merged in: nothing is known of their keys and values.
                _ = Infer(entry.Value);
                merges = true;
                continue;
            }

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

        return !merges && key is { } keyType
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

    private StaticType InferCall(
        QualifiedName name,
        SourceSpan[] locations,
        StaticType?[] types,
        IReadOnlyList<Expression> arguments,
        Expression? operand
    )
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
            else if (!CanConvert(argument, expected) || !BranchesConvert(ArgumentAt(arguments, operand, i), expected))
            {
                throw TypeError(locations[i]);
            }
        }

        var result = signature.Result.ToStaticType();
        return open is null
            ? result
            : StaticType.Of(StaticItemType.Function(open, result), StaticOccurrence.ExactlyOne);
    }

    // The expression of the argument at a position of the call; the operand of an arrow is the first argument.
    private static Expression? ArgumentAt(IReadOnlyList<Expression> arguments, Expression? operand, int index)
    {
        if (operand is not null)
        {
            return index == 0 ? operand : arguments[index - 1];
        }

        return arguments[index];
    }

    // XPath 4.0: the branches of a conditional argument are checked one by one, because the union of their types hides a branch that cannot
    // convert (`if (...) then . else 1` is item(), which passes). A branch of any other expression is covered by the check of the whole type.
    private bool BranchesConvert(Expression? argument, StaticType expected)
    {
        if (_environment.Context.Version != XPathVersion.V40)
        {
            return true;
        }

        while (argument is ParenthesizedExpression parenthesized)
        {
            argument = parenthesized.Inner;
        }

        if (argument is not IfExpression conditional)
        {
            return true;
        }

        return BranchConverts(conditional.Then, expected) && BranchConverts(conditional.Else, expected);
    }

    private bool BranchConverts(Expression branch, StaticType expected) =>
        CanConvert(Infer(branch), expected) && BranchesConvert(branch, expected);

    private StaticType InferDynamicCall(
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

    // The function conversion rules (XPath 3.1, 3.1.5.2) as far as they decide statically that a value of the argument type cannot be
    // accepted: every item type of the argument must be a subtype of, promote to, or be cast to an item type of the parameter, or be
    // wider than it (the dynamic check stays for a wider type).
    private bool CanConvert(StaticType argument, StaticType expected)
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
            var converts = false;
            foreach (var wanted in expected.Alternatives)
            {
                converts |= ItemConverts(given, wanted);
            }

            if (!converts)
            {
                return false;
            }
        }

        return true;
    }

    // A wider given type may hold a value of the wanted type; an untyped atomic value is cast; maps and arrays are function items.
    // A function item must also have a result that can be of the wanted result type.
    private bool ItemConverts(StaticItemType given, StaticItemType wanted) =>
        given.IsSubtypeOrPromotable(wanted)
        || IsImplicitCast(given, wanted)
        || wanted.IsSubtypeOf(given)
        || (given.Kind == StaticItemKind.Atomic && given.AtomicType == XdmTypeId.UntypedAtomic)
        || (
            IsFunctionItem(given)
            && IsFunctionItem(wanted)
            && (
                given.Kind != StaticItemKind.Function
                || wanted.Kind != StaticItemKind.Function
                || given.Result is not { } result
                || wanted.Result is not { } wantedResult
                || ResultFits(result, wantedResult)
            )
        );

    // The result of a function item must be a subtype of the result type that the function type expects: an item type that is a subtype
    // must also keep within the occurrence; a wider item type stays accepted, because the dynamic check decides it.
    private bool ResultFits(StaticType given, StaticType wanted)
    {
        if (given.Alternatives.Count == 0 || wanted.Alternatives.Count == 0)
        {
            return given.Alternatives.Count == 0 ? AllowsEmpty(wanted) : AllowsEmpty(given);
        }

        var within =
            StaticOccurrences.Minimum(given.Quantifier) >= StaticOccurrences.Minimum(wanted.Quantifier)
            && StaticOccurrences.Maximum(given.Quantifier) <= StaticOccurrences.Maximum(wanted.Quantifier);
        foreach (var item in given.Alternatives)
        {
            var fits = false;
            foreach (var target in wanted.Alternatives)
            {
                fits |= item.IsSubtypeOrPromotable(target) ? within : ItemConverts(item, target);
            }

            if (!fits)
            {
                return false;
            }
        }

        return true;
    }

    // XPath 4.0, Coercion Rules, Implicit Casting: a numeric item converts to any numeric type that is required, and xs:hexBinary and
    // xs:base64Binary convert to each other. The cast decides the value at run time, so the static check accepts every such pair.
    private bool IsImplicitCast(StaticItemType given, StaticItemType wanted)
    {
        if (
            _environment.Context.Version < XPathVersion.V40
            || given.Kind != StaticItemKind.Atomic
            || wanted.Kind != StaticItemKind.Atomic
        )
        {
            return false;
        }

        var numeric =
            wanted.AtomicType == XdmTypeId.XsDecimal
            || wanted.AtomicType == XdmTypeId.XsFloat
            || wanted.AtomicType == XdmTypeId.XsDouble;
        if (numeric)
        {
            return XdmTypes.IsDerivedFrom(given.AtomicType, XdmTypeId.XsDecimal)
                || XdmTypes.IsDerivedFrom(given.AtomicType, XdmTypeId.XsFloat)
                || XdmTypes.IsDerivedFrom(given.AtomicType, XdmTypeId.XsDouble);
        }

        var hex = XdmTypes.Get("hexBinary");
        var base64 = XdmTypes.Get("base64Binary");
        return (wanted.AtomicType == hex || wanted.AtomicType == base64)
            && (XdmTypes.IsDerivedFrom(given.AtomicType, hex) || XdmTypes.IsDerivedFrom(given.AtomicType, base64));
    }

    /// <summary>Gets a value indicating whether a literal argument can never convert to the declared type of a parameter.</summary>
    /// <param name="environment">The static type environment.</param>
    /// <param name="literal">The argument expression; any expression that is not a literal gives <see langword="false"/>.</param>
    /// <param name="declared">The declared parameter type.</param>
    /// <returns><see langword="true"/> when the literal is a static type error for the parameter (XPTY0004).</returns>
    internal static bool IsLiteralTypeError(
        StaticTypeEnvironment environment,
        Expression literal,
        SequenceTypeInfo declared
    )
    {
        if (literal is not (StringLiteral or IntegerLiteral or DecimalLiteral or DoubleLiteral))
        {
            return false;
        }

        var inferrer = new StaticTypeInferrer(environment);
        return !inferrer.CanConvert(inferrer.Infer(literal), declared.ToStaticType());
    }

    private static bool IsFunctionItem(StaticItemType item) =>
        item.Kind is StaticItemKind.Function or StaticItemKind.Map or StaticItemKind.Array;

    private static XPathException TypeError(SourceSpan location) =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
}
