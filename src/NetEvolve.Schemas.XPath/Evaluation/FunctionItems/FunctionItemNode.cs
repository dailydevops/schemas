namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of an inline function expression (XPath 3.0, 3.1.7): one function item that holds the closure.</summary>
internal sealed class FunctionItemNode : ExecutableNode
{
    private readonly XPathQName[] _free;
    private readonly int[] _freeSlots;

    /// <summary>Initializes a new instance of the <see cref="FunctionItemNode"/> class.</summary>
    /// <param name="signature">The signature.</param>
    /// <param name="parameters">The expanded names of the parameters.</param>
    /// <param name="body">The body.</param>
    /// <param name="free">The free variables of the body, which the function captures by value.</param>
    /// <param name="freeSlots">The host slot each free variable is read from, -1 for a variable that is bound by name; parallel to <paramref name="free"/>.</param>
    /// <param name="bodyDepth">The depth of the body tree, the evaluation recursing once per level.</param>
    /// <param name="form">The token sequence of the inline function expression; <see langword="null"/> when unknown.</param>
    /// <param name="statics">The static context the expression was compiled under, which two equivalent function items share.</param>
    public FunctionItemNode(
        FunctionSignature signature,
        XPathQName[] parameters,
        ExecutableNode body,
        XPathQName[] free,
        int[] freeSlots,
        int bodyDepth,
        string? form = null,
        object? statics = null
    )
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(free);
        ArgumentNullException.ThrowIfNull(freeSlots);

        Signature = signature;
        Parameters = parameters;
        Body = body;
        _free = free;
        _freeSlots = freeSlots;
        BodyDepth = bodyDepth;
        Form = form;
        Statics = statics;
    }

    /// <summary>Gets the annotations of the inline function expression (XQuery 4.0), none when it has none.</summary>
    public IReadOnlyList<FunctionAnnotation> Annotations { get; internal set; } = FunctionAnnotation.None;

    /// <summary>
    /// Gets the coercion plans of the parameters under XPath 4.0, which convert the members of an array, map, or record argument; an entry is <see langword="null"/> for a parameter that the function conversion rules convert.
    /// <see langword="null"/> when no parameter has such a type.
    /// </summary>
    public CoercionPlan?[]? ParameterPlans { get; internal set; }

    /// <summary>Gets the coercion plan of the result under XPath 4.0 when its type is an array, map, or record type; otherwise <see langword="null"/>.</summary>
    public CoercionPlan? ResultPlan { get; internal set; }

    /// <summary>Gets the signature of the function; its arity is the number of parameters.</summary>
    public FunctionSignature Signature { get; }

    /// <summary>Gets the expanded names of the parameters.</summary>
    public XPathQName[] Parameters { get; }

    /// <summary>Gets the body.</summary>
    public ExecutableNode Body { get; }

    /// <summary>Gets the depth of the body tree.</summary>
    public int BodyDepth { get; }

    /// <summary>Gets the token sequence of the expression; <see langword="null"/> when unknown.</summary>
    public string? Form { get; }

    /// <summary>Gets the static context the expression was compiled under.</summary>
    public object? Statics { get; }

    /// <summary>Finds the positions among the free variables of the body of the variables that a function item captured.</summary>
    /// <param name="captured">The names of the captured variables, which are free variables in the order of the body.</param>
    /// <returns>The zero-based position of each captured variable, which the token sequence names it by.</returns>
    internal int[] FreePositions(XPathQName[] captured)
    {
        var positions = new int[captured.Length];
        var next = 0;
        for (var i = 0; i < captured.Length; i++)
        {
            while (next < _free.Length && _free[next] != captured[i])
            {
                next++;
            }

            positions[i] = next++;
        }

        return positions;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // A free variable that has no value yet is not captured: reading it in the body is XPDY0002 as everywhere else.
        var names = new XPathQName[_free.Length];
        var values = new XdmSequence[_free.Length];
        var count = 0;
        var variables = context.Variables;
        List<(XPathQName Name, int Slot)>? late = null;
        for (var i = 0; i < _free.Length; i++)
        {
            if (
                _freeSlots[i] >= 0
                    ? !variables.IsPendingSlot(_freeSlots[i]) && variables.TryGetSlot(_freeSlots[i], out var value)
                    : variables.TryGet(_free[i], out value)
            )
            {
                names[count] = _free[i];
                values[count++] = value;
            }
            else if (_freeSlots[i] >= 0)
            {
                // A host variable that is still being computed, as a global variable is while its own value is built (XSLT 4.0, a
                // global variable is in scope in its definition): the function reads it when it is called.
                (late ??= []).Add((_free[i], _freeSlots[i]));
            }
        }

        if (count < names.Length)
        {
            System.Array.Resize(ref names, count);
            System.Array.Resize(ref values, count);
        }

        var slots = CapturedSlots.Of(context);
        var function =
            late is null && !CapturedSlots.IsNeeded(context)
                ? new InlineFunction(this, names, values)
                : new LateBoundInlineFunction(
                    this,
                    names,
                    values,
                    late is null ? null : new LateBoundVariables(variables, late),
                    slots
                );

        return XdmSequence.Create(XdmItem.FromFunction(function));
    }
}
