namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Base of the <see langword="for"/> and quantified expressions: one range variable that takes each item of the source in turn, and a body that is
/// evaluated with the variable bound. An expression with several variables is a chain of these nodes, the next variable being bound
/// inside the body of the previous one, so a later source sees the earlier variables.
/// </summary>
/// <remarks>
/// <para>
/// The variable is bound in the variables of the evaluation context and the binding it shadows is put back when the loop ends, by
/// completion, by a decision, or by an error, so an outer variable of the same name, or none, is what the rest of the evaluation sees.
/// The focus is not changed.
/// </para>
/// <para>
/// Under XPath 4.0 the variable can declare an item type, checked for each item before it is bound (XPTY0004), and a position variable that
/// takes the one-based position of the item in the source.
/// </para>
/// <para>
/// A source that is a <see cref="RangeNode"/> is counted through without building a sequence. Any other source is evaluated once per
/// binding of the outer variables and read by index.
/// </para>
/// </remarks>
internal abstract class BindingNode : ExecutableNode
{
    private readonly XPathQName _name;
    private readonly ExecutableNode _source;
    private readonly XPathQName? _position;
    private readonly SequenceTypeMatcher? _itemType;
    private readonly CoercionPlan? _coercion;
    private readonly SourceSpan _location;
    private readonly StructuredBinding? _structured;

    /// <summary>Initializes a new instance of the <see cref="BindingNode"/> class.</summary>
    /// <param name="name">The expanded name of the range variable.</param>
    /// <param name="source">The expression whose items the variable takes.</param>
    /// <param name="body">The expression evaluated for each item.</param>
    /// <exception cref="System.ArgumentNullException">An expression is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentException">The local name of <paramref name="name"/> is empty.</exception>
    protected BindingNode(XPathQName name, ExecutableNode source, ExecutableNode body)
        : this(name, source, body, null, null, default) { }

    /// <summary>Initializes a new instance of the <see cref="BindingNode"/> class with the XPath 4.0 position variable and item type.</summary>
    /// <param name="name">The expanded name of the range variable.</param>
    /// <param name="source">The expression whose items the variable takes.</param>
    /// <param name="body">The expression evaluated for each item.</param>
    /// <param name="position">The expanded name of the position variable, or <see langword="null"/> when there is none.</param>
    /// <param name="itemType">The type each item must match, or <see langword="null"/> when none is declared.</param>
    /// <param name="location">The location reported with XPTY0004 when an item does not match.</param>
    /// <param name="structured">The XPath 4.0 member or entry binding, or <see langword="null"/> for the items of the source.</param>
    /// <param name="coercion">The coercion plan of the declared item type (XPath 4.0), or <see langword="null"/> when an item only has to match.</param>
    /// <exception cref="System.ArgumentNullException">An expression is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentException">The local name of <paramref name="name"/> is empty.</exception>
    protected BindingNode(
        XPathQName name,
        ExecutableNode source,
        ExecutableNode body,
        XPathQName? position,
        SequenceTypeMatcher? itemType,
        SourceSpan location,
        StructuredBinding? structured = null,
        CoercionPlan? coercion = null
    )
    {
        ArgumentNullException.ThrowIfNullOrEmpty(name.LocalName, nameof(name));
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(body);

        _name = name;
        _source = source;
        Body = body;
        _position = position;
        _itemType = itemType;
        _location = location;
        _structured = structured;
        _coercion = coercion;
    }

    /// <summary>Gets the expression evaluated for each item.</summary>
    protected ExecutableNode Body { get; }

    /// <summary>Visits one binding: the variable is bound.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="state">The state of the loops.</param>
    /// <returns><see langword="false"/> to stop with the remaining items unread.</returns>
    protected abstract bool Visit(XPathEvaluationContext context, ref BindingState state);

    /// <summary>Binds the variable to each item of the source in turn and visits it.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="state">The state of the loops.</param>
    /// <returns><see langword="false"/> when a visit stopped the loop.</returns>
    protected bool Iterate(XPathEvaluationContext context, ref BindingState state)
    {
        if (_structured is not null)
        {
            return IterateStructured(context, ref state, _structured);
        }

        var variables = context.Variables;
        var shadowed = variables.TryGet(_name, out var previous);
        var positionShadowed = false;
        var previousPosition = default(XdmSequence);
        if (_position is { } positionName)
        {
            positionShadowed = variables.TryGet(positionName, out previousPosition);
        }

        try
        {
            var items = default(XdmSequence);
            if (_source is RangeNode range)
            {
                if (range.TryGetBounds(context, out var first, out var last, out items))
                {
                    for (var value = first; ; value++)
                    {
                        context.Charge(1);
                        Bind(context, XdmItem.FromInteger(value), value - first + 1);
                        if (!Visit(context, ref state))
                        {
                            return false;
                        }

                        // The comparison comes before the increment, so a range that ends at long.MaxValue does not overflow.
                        if (value == last)
                        {
                            return true;
                        }
                    }
                }
            }
            else
            {
                items = _source.Evaluate(context);
            }

            var count = items.Count;
            for (var i = 0; i < count; i++)
            {
                context.Charge(1);
                Bind(context, items[i], i + 1);
                if (!Visit(context, ref state))
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            if (shadowed)
            {
                variables.Set(_name, previous);
            }
            else
            {
                variables.Remove(_name);
            }

            if (_position is { } positionName2)
            {
                if (positionShadowed)
                {
                    variables.Set(positionName2, previousPosition);
                }
                else
                {
                    variables.Remove(positionName2);
                }
            }
        }
    }

    // XPath 4.0: the members of every array, or the keys and values of the entries of every map, of the binding sequence in order. The position
    // variable counts across all of them. An item of another kind is a type error, which is raised before the first iteration.
    private bool IterateStructured(XPathEvaluationContext context, ref BindingState state, StructuredBinding structured)
    {
        var source = _source.Evaluate(context);
        for (var n = 0; n < source.Count; n++)
        {
            var kind = source[n];
            var accepted =
                structured.Kind == ForBindingKind.Member
                    ? XdmArray.TryGet(kind, out var candidate) && candidate is not null
                    : kind.TryGetFunction(out var function) && function is XdmMap;
            if (!accepted)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
            }
        }

        var variables = context.Variables;
        var names = new[] { _name, _position, structured.ValueName, structured.ValuePosition };
        var shadowed = new bool[names.Length];
        var previous = new XdmSequence[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            if (names[i] is { } declared)
            {
                shadowed[i] = variables.TryGet(declared, out previous[i]);
            }
        }

        try
        {
            long position = 0;
            for (var n = 0; n < source.Count; n++)
            {
                var item = source[n];
                if (structured.Kind == ForBindingKind.Member)
                {
                    _ = XdmArray.TryGet(item, out var array);
                    for (var i = 0; i < array!.Size; i++)
                    {
                        context.Charge(1);
                        BindStructured(context, _name, _itemType, structured.Coercion, array[i], ++position, _position);
                        if (!Visit(context, ref state))
                        {
                            return false;
                        }
                    }

                    continue;
                }

                _ = item.TryGetFunction(out var function);
                var entries = ((XdmMap)function!).Entries();
                for (var i = 0; i < entries.Length; i++)
                {
                    context.Charge(1);
                    var entry = entries[i];
                    position++;
                    switch (structured.Kind)
                    {
                        case ForBindingKind.Key:
                            BindStructured(
                                context,
                                _name,
                                _itemType,
                                structured.Coercion,
                                XdmSequence.Create(entry.Key),
                                position,
                                _position
                            );
                            break;
                        case ForBindingKind.Value:
                            BindStructured(
                                context,
                                _name,
                                _itemType,
                                structured.Coercion,
                                entry.Value,
                                position,
                                _position
                            );
                            break;
                        default:
                            BindStructured(
                                context,
                                _name,
                                _itemType,
                                structured.Coercion,
                                XdmSequence.Create(entry.Key),
                                position,
                                _position
                            );
                            BindStructured(
                                context,
                                structured.ValueName!.Value,
                                structured.ValueType,
                                structured.ValueCoercion,
                                entry.Value,
                                position,
                                structured.ValuePosition
                            );
                            break;
                    }

                    if (!Visit(context, ref state))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
        finally
        {
            for (var i = 0; i < names.Length; i++)
            {
                if (names[i] is not { } declared)
                {
                    continue;
                }

                if (shadowed[i])
                {
                    variables.Set(declared, previous[i]);
                }
                else
                {
                    variables.Remove(declared);
                }
            }
        }
    }

    // Checks the value against the declared type, then binds the variable and its position variable.
    private void BindStructured(
        XPathEvaluationContext context,
        XPathQName name,
        SequenceTypeMatcher? type,
        CoercionPlan? coercion,
        XdmSequence value,
        long position,
        XPathQName? positionName
    )
    {
        if (coercion is not null)
        {
            // XPath 4.0: the member, key, or value is converted by the coercion rules of the declared type (promotion, atomization, casting of untyped values).
            try
            {
                value = coercion.Coerce(value, context.Annotations, context.Limits, context);
            }
            catch (XPathException failure) when (failure.Diagnostic.QName == XPathErrorCodes.XPTY0004)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
            }
        }
        else if (type is not null && !type.Matches(value, context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
        }

        var variables = context.Variables;
        variables.Set(name, value);
        if (positionName is { } declared)
        {
            variables.Set(declared, XdmItem.FromInteger(position));
        }
    }

    // Checks the item against the declared type, then binds the variable and the position variable.
    private void Bind(XPathEvaluationContext context, in XdmItem item, long position)
    {
        var value = XdmSequence.Create(item);
        if (_coercion is not null)
        {
            // XPath 4.0: the item is converted by the coercion rules of the declared type; it can become several items, or none, which the cardinality rejects.
            try
            {
                value = _coercion.Coerce(value, context.Annotations, context.Limits, context);
            }
            catch (XPathException failure) when (failure.Diagnostic.QName == XPathErrorCodes.XPTY0004)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
            }
        }
        else if (_itemType is not null && !_itemType.Matches(value, context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
        }

        var variables = context.Variables;
        variables.Set(_name, value);
        if (_position is { } positionName)
        {
            variables.Set(positionName, XdmItem.FromInteger(position));
        }
    }
}
