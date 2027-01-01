namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The argument of a call of a declared function that is a reference to a variable of the host. While the host still computes that variable, and the function never
/// reads the parameter, the argument stays unevaluated and the call passes the empty sequence, so the call does not need the value that is not there yet (XQuery 4.0,
/// variable declarations that refer to a function). In every other case the argument is the reference itself.
/// </summary>
internal sealed class PendingArgumentNode : ExecutableNode
{
    private readonly HostVariableNode _reference;
    private readonly XPathFunction _function;
    private readonly int _index;

    /// <summary>Initializes a new instance of the <see cref="PendingArgumentNode"/> class.</summary>
    /// <param name="reference">The reference to the variable.</param>
    /// <param name="function">The called function.</param>
    /// <param name="index">The position of the argument among the arguments of the call.</param>
    public PendingArgumentNode(HostVariableNode reference, XPathFunction function, int index)
    {
        _reference = reference;
        _function = function;
        _index = index;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Variables.IsPendingSlot(_reference.Slot) && _function.DefersPendingArgument(_index)
            ? XdmSequence.Empty
            : _reference.Evaluate(context);
    }
}
