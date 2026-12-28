namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of <c>E coerce as T</c> (XPath 4.0): the operand converted by the coercion rules, or XPTY0004.</summary>
/// <remarks>See <see cref="CoercionPlan"/> for the rules and their limitations.</remarks>
internal sealed class CoerceNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly CoercionPlan _plan;

    /// <summary>Initializes a new instance of the <see cref="CoerceNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="plan">The coercion plan of the required type.</param>
    public CoerceNode(ExecutableNode operand, CoercionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(operand);

        _operand = operand;
        _plan = plan;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The operand cannot be converted (XPTY0004, or the casting error of an untyped value).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _plan.Coerce(_operand.Evaluate(context), context.Annotations, context.Limits, context);
    }
}
