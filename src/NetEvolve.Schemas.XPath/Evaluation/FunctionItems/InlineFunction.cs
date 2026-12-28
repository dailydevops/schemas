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
internal sealed class InlineFunction : XdmFunction
{
    private readonly XPathQName[] _parameters;
    private readonly ExecutableNode _body;
    private readonly XPathQName[] _closureNames;
    private readonly XdmSequence[] _closureValues;
    private readonly int _bodyDepth;
    private readonly string? _form;
    private readonly object? _statics;
    private XPathQName[] _lateNames = [];
    private int[] _lateSlots = [];
    private XPathVariables? _lateVariables;

    /// <summary>Initializes a new instance of the <see cref="InlineFunction"/> class.</summary>
    /// <param name="signature">The signature; its arity is the number of parameters.</param>
    /// <param name="parameters">The expanded names of the parameters.</param>
    /// <param name="body">The body.</param>
    /// <param name="closureNames">The names of the captured variables.</param>
    /// <param name="closureValues">The values of the captured variables, in the order of the names.</param>
    /// <param name="bodyDepth">The depth of the body tree, the evaluation recursing once per level.</param>
    /// <param name="form">The token sequence of the inline function expression; <see langword="null"/> when unknown.</param>
    /// <param name="statics">The static context the expression was compiled under, which two equivalent function items share.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public InlineFunction(
        FunctionSignature signature,
        XPathQName[] parameters,
        ExecutableNode body,
        XPathQName[] closureNames,
        XdmSequence[] closureValues,
        int bodyDepth,
        string? form = null,
        object? statics = null
    )
        : base(null, signature)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(closureNames);
        ArgumentNullException.ThrowIfNull(closureValues);

        _parameters = parameters;
        _body = body;
        _closureNames = closureNames;
        _closureValues = closureValues;
        _bodyDepth = bodyDepth;
        _form = form;
        _statics = statics;
    }

    /// <summary>
    /// Adds the host variables that had no value when the function was created: the function reads them from the slots of
    /// <paramref name="variables"/> when it is called, because the variable that holds the function is still being computed at creation.
    /// </summary>
    /// <param name="variables">The variable table that holds the slots, the one of the evaluation that created the function.</param>
    /// <param name="late">The names and host slots of the variables.</param>
    internal void AddLateBound(XPathVariables variables, List<(XPathQName Name, int Slot)> late)
    {
        _lateVariables = variables;
        _lateNames = new XPathQName[late.Count];
        _lateSlots = new int[late.Count];
        for (var i = 0; i < _lateNames.Length; i++)
        {
            _lateNames[i] = late[i].Name;
            _lateSlots[i] = late[i].Slot;
        }
    }

    /// <inheritdoc />
    internal override int BodyDepth => _bodyDepth;

    /// <inheritdoc />
    /// <remarks>
    /// The two inline function expressions have the same token sequence and the same static context, and the variables they captured
    /// have the same names and <see cref="FunctionEquivalence.Identical(in XdmSequence, in XdmSequence, XPathEvaluationContext, int)">identical</see> values.
    /// A function that still waits for a global variable is equivalent to itself only.
    /// </remarks>
    internal override bool IsRecognizablyEquivalent(XdmFunction other, XPathEvaluationContext context, int depth)
    {
        if (
            other is not InlineFunction inline
            || _form is null
            || !string.Equals(_form, inline._form, StringComparison.Ordinal)
            || !ReferenceEquals(_statics, inline._statics)
            || _lateNames.Length != 0
            || inline._lateNames.Length != 0
            || _closureNames.Length != inline._closureNames.Length
        )
        {
            return false;
        }

        for (var i = 0; i < _closureNames.Length; i++)
        {
            if (
                _closureNames[i] != inline._closureNames[i]
                || !FunctionEquivalence.Identical(in _closureValues[i], in inline._closureValues[i], context, depth)
            )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds a parameter by its unprefixed name, for a keyword argument (XPath 4.0).</summary>
    /// <param name="name">The name.</param>
    /// <returns>The zero-based position, or -1 when there is no such parameter.</returns>
    internal int IndexOfParameter(string name) =>
        Array.FindIndex(_parameters, p =>
            p.NamespaceName.Length == 0 && string.Equals(p.LocalName, name, StringComparison.Ordinal)
        );

    /// <inheritdoc />
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The function conversion comes first, so that a bad argument leaves the variables untouched.
        var converted = new XdmSequence[_parameters.Length];
        for (var i = 0; i < converted.Length; i++)
        {
            converted[i] = FunctionConversion.Convert(
                arguments[i],
                Signature.Parameter(i).Conversion,
                context.Annotations,
                context: context
            );
        }

        var variables = context.Variables;
        var closure = _closureNames.Length;
        var lateEnd = closure + _lateNames.Length;
        var count = lateEnd + _parameters.Length;
        var names = new XPathQName[count];
        var previous = new XdmSequence[count];
        var shadowed = new bool[count];
        var focus = context.Focus;
        for (var i = 0; i < count; i++)
        {
            names[i] =
                i < closure ? _closureNames[i]
                : i < lateEnd ? _lateNames[i - closure]
                : _parameters[i - lateEnd];
            shadowed[i] = variables.TryGet(names[i], out previous[i]);
        }

        try
        {
            for (var i = 0; i < _closureNames.Length; i++)
            {
                variables.Set(_closureNames[i], _closureValues[i]);
            }

            for (var i = 0; i < _lateNames.Length; i++)
            {
                // The variable is bound by now, or it is the one whose value is being computed: it stays unbound, so a read is
                // the unbound-variable error, and a variable of the caller that has the same name stays hidden.
                if (_lateVariables!.TryGetSlot(_lateSlots[i], out var late))
                {
                    variables.Set(_lateNames[i], late);
                }
                else
                {
                    variables.Remove(_lateNames[i]);
                    variables.LateUnbound++;
                }
            }

            for (var i = 0; i < _parameters.Length; i++)
            {
                variables.Set(_parameters[i], converted[i]);
            }

            context.RestoreFocus(default);
            return FunctionConversion.Convert(
                _body.Evaluate(context),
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
