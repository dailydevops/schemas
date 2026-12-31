namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function item of a partial function application (XPath 3.0, 3.1.8): a function with some arguments fixed. The fixed arguments were
/// evaluated and converted once, when the item was created; its arity is the number of placeholders. The item is anonymous under XPath 3.1 and
/// lower; under XPath 4.0 it keeps the name of the function that it binds.
/// </summary>
internal sealed class PartialFunction : XdmFunction
{
    private readonly XdmFunction _target;
    private readonly XdmSequence[] _fixed;
    private readonly int[] _open;

    /// <summary>Initializes a new instance of the <see cref="PartialFunction"/> class.</summary>
    /// <param name="signature">The signature of the item: the parameters of the target at the open positions, and its result.</param>
    /// <param name="target">The function that the application calls.</param>
    /// <param name="fixedArguments">One value per parameter of the target; the values at the open positions are ignored.</param>
    /// <param name="open">The zero-based positions of the placeholders, in order.</param>
    /// <param name="retainName"><see langword="true"/> to give the item the name of the target (XPath 4.0); otherwise the item is anonymous.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public PartialFunction(
        FunctionSignature signature,
        XdmFunction target,
        XdmSequence[] fixedArguments,
        int[] open,
        bool retainName = false
    )
        : base(retainName ? target?.Name : null, signature)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(fixedArguments);
        ArgumentNullException.ThrowIfNull(open);

        _target = target;
        _fixed = fixedArguments;
        _open = open;
    }

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _target.Annotations;

    /// <inheritdoc />
    /// <remarks>Both bind the same positions of equivalent functions, and the arguments they bind are identical.</remarks>
    internal override bool IsRecognizablyEquivalent(XdmFunction other, XPathEvaluationContext context, int depth)
    {
        if (
            other is not PartialFunction partial
            || _fixed.Length != partial._fixed.Length
            || _open.Length != partial._open.Length
            || !(
                ReferenceEquals(_target, partial._target)
                || _target.IsRecognizablyEquivalent(partial._target, context, depth)
            )
        )
        {
            return false;
        }

        for (var i = 0; i < _open.Length; i++)
        {
            if (_open[i] != partial._open[i])
            {
                return false;
            }
        }

        var next = 0;
        for (var i = 0; i < _fixed.Length; i++)
        {
            if (next < _open.Length && _open[next] == i)
            {
                next++;
            }
            else if (!FunctionEquivalence.Identical(in _fixed[i], in partial._fixed[i], context, depth))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var all = (XdmSequence[])_fixed.Clone();
        for (var i = 0; i < _open.Length; i++)
        {
            all[_open[i]] = arguments[i];
        }

        return FunctionInvoker.Call(_target, context, all, default(SourceSpan));
    }
}
