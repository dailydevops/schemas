namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function item of an inline function expression (XPath 3.0, 3.1.7): the body, the parameter names, and the closure, the values that
/// the free variables of the body had when the function was created. The body runs without a focus.
/// </summary>
/// <remarks>
/// The call binds the closure and the parameters in the variable table of the context and restores what they shadowed afterwards,
/// the way the binding of a <see langword="for"/> expression does, so the variables of the caller are not visible to the body.
/// </remarks>
internal class InlineFunction : XdmFunction
{
    // What every function item of one expression shares is read from the node, so that a function item holds its closure only.
    private readonly FunctionItemNode _node;
    private readonly XPathQName[] _closureNames;
    private readonly XdmSequence[] _closureValues;

    /// <summary>Initializes a new instance of the <see cref="InlineFunction"/> class.</summary>
    /// <param name="node">The inline function expression: the signature, the parameters, and the body.</param>
    /// <param name="closureNames">The names of the captured variables.</param>
    /// <param name="closureValues">The values of the captured variables, in the order of the names.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public InlineFunction(FunctionItemNode node, XPathQName[] closureNames, XdmSequence[] closureValues)
        : base(null, node.Signature)
    {
        ArgumentNullException.ThrowIfNull(closureNames);
        ArgumentNullException.ThrowIfNull(closureValues);

        _node = node;
        _closureNames = closureNames;
        _closureValues = closureValues;
    }

    /// <summary>
    /// Gets the host variables that had no value when the function was created, <see langword="null"/> when every captured variable had
    /// one. Only <see cref="LateBoundInlineFunction"/> has them, so that every other function item does not pay for the fields.
    /// </summary>
    private protected virtual LateBoundVariables? Late => null;

    /// <summary>
    /// Gets the host slots that the body reads, as they were when the item was created; nothing unless a module provider is in force.
    /// Only <see cref="LateBoundInlineFunction"/> holds them.
    /// </summary>
    private protected virtual CapturedSlots Slots => default;

    /// <inheritdoc />
    internal override int BodyDepth => _node.BodyDepth;

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _node.Annotations;

    /// <inheritdoc />
    /// <remarks>
    /// The two inline function expressions have the same token sequence, which names the parameters and the captured variables by position, and the same static context, and the variables they captured
    /// have the same positions among the free variables and <see cref="FunctionEquivalence.Identical(in XdmSequence, in XdmSequence, XPathEvaluationContext, int)">identical</see> values.
    /// A function that still waits for a global variable is equivalent to itself only.
    /// </remarks>
    internal override bool IsRecognizablyEquivalent(XdmFunction other, XPathEvaluationContext context, int depth)
    {
        if (
            other is not InlineFunction inline
            || _node.Form is null
            || !string.Equals(_node.Form, inline._node.Form, StringComparison.Ordinal)
            || !ReferenceEquals(_node.Statics, inline._node.Statics)
            || Late is not null
            || inline.Late is not null
            || _closureNames.Length != inline._closureNames.Length
        )
        {
            return false;
        }

        var positions = _node.FreePositions(_closureNames);
        var otherPositions = inline._node.FreePositions(inline._closureNames);
        for (var i = 0; i < _closureNames.Length; i++)
        {
            // The form names a captured variable by its position among the free variables of the body, so that is what pairs the values.
            if (
                positions[i] != otherPositions[i]
                || !FunctionEquivalence.Identical(in _closureValues[i], in inline._closureValues[i], context, depth)
            )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds a parameter by its expanded name, for a keyword argument (XPath 4.0).</summary>
    /// <param name="name">The name.</param>
    /// <returns>The zero-based position, or -1 when there is no such parameter.</returns>
    internal int IndexOfParameter(XPathQName name) => Array.IndexOf(_node.Parameters, name);

    /// <inheritdoc />
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        using var captured = Slots.Enter(context);

        // The function conversion comes first, so that a bad argument leaves the variables untouched.
        var parameters = _node.Parameters;
        var converted = new XdmSequence[parameters.Length];
        for (var i = 0; i < converted.Length; i++)
        {
            converted[i] = _node.ParameterPlans?[i] is { } plan
                ? plan.Coerce(arguments[i], context.Annotations, context.Limits, context)
                : FunctionConversion.Convert(
                    arguments[i],
                    Signature.Parameter(i).Conversion,
                    context.Annotations,
                    context: context
                );
        }

        var variables = context.Variables;
        var closure = _closureNames.Length;
        var late = Late;
        var lateNames = late?.Names ?? [];
        var lateEnd = closure + lateNames.Length;
        var count = lateEnd + parameters.Length;
        var names = new XPathQName[count];
        var previous = new XdmSequence[count];
        var shadowed = new bool[count];
        var focus = context.Focus;
        for (var i = 0; i < count; i++)
        {
            names[i] =
                i < closure ? _closureNames[i]
                : i < lateEnd ? lateNames[i - closure]
                : parameters[i - lateEnd];
            shadowed[i] = variables.TryGet(names[i], out previous[i]);
        }

        try
        {
            for (var i = 0; i < _closureNames.Length; i++)
            {
                variables.Set(_closureNames[i], _closureValues[i]);
            }

            for (var i = 0; i < lateNames.Length; i++)
            {
                // The variable is bound by now, or it is the one whose value is being computed: it stays unbound, so a read is
                // the unbound-variable error, and a variable of the caller that has the same name stays hidden.
                // The second read is for a function that left a loaded module: the slots it was created with are current on this context only.
                if (
                    late!.Variables.TryGetSlot(late.Slots[i], out var value)
                    || variables.TryGetSlot(late.Slots[i], out value)
                )
                {
                    variables.Set(lateNames[i], value);
                }
                else
                {
                    variables.Remove(lateNames[i]);
                    variables.LateUnbound++;
                }
            }

            for (var i = 0; i < parameters.Length; i++)
            {
                variables.Set(parameters[i], converted[i]);
            }

            context.RestoreFocus(default);
            var result = _node.Body.Evaluate(context);
            return _node.ResultPlan is { } resultPlan
                ? resultPlan.Coerce(result, context.Annotations, context.Limits, context)
                : FunctionConversion.Convert(
                    result,
                    Signature.Result.Conversion,
                    context.Annotations,
                    context: context
                );
        }
        finally
        {
            context.RestoreFocus(focus);
            for (var i = count - 1; i >= 0; i--)
            {
                if (shadowed[i])
                {
                    variables.Set(names[i], previous[i]);
                }
                else
                {
                    variables.Remove(names[i]);
                }
            }
        }
    }
}
