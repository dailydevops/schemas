namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of <c>E cast as T</c> and <c>E castable as T</c> for a choice, enumeration, record, map, or array target (XPath 4.0).
/// </summary>
/// <remarks>
/// The empty sequence gives the empty sequence with the optional marker and XPTY0004 without it (<see langword="false"/> for <c>castable as</c>); more than one item is XPTY0004.
/// See <see cref="TypedCastPlan"/> for the conversion of one item.
/// </remarks>
internal sealed class TypedCastNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly TypedCastPlan _plan;
    private readonly bool _allowsEmpty;
    private readonly bool _castable;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="TypedCastNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="plan">The bound target type.</param>
    /// <param name="allowsEmpty">Whether the optional marker is present.</param>
    /// <param name="castable">Whether the node is <c>castable as</c>, which reports instead of raising.</param>
    /// <param name="location">The location of the expression, reported with a dynamic error.</param>
    public TypedCastNode(
        ExecutableNode operand,
        TypedCastPlan plan,
        bool allowsEmpty,
        bool castable,
        SourceSpan location
    )
    {
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(plan);

        _operand = operand;
        _plan = plan;
        _allowsEmpty = allowsEmpty;
        _castable = castable;
        _location = location;
    }

    /// <summary>Gets the operand.</summary>
    public ExecutableNode Operand => _operand;

    /// <inheritdoc />
    /// <exception cref="XPathException">The cast fails (XPTY0004, FORG0001, or another casting error); only for <c>cast as</c>.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand.Evaluate(context);
        if (value.Count == 0 && _allowsEmpty)
        {
            return _castable ? XdmSequence.Create(XdmItem.FromBoolean(true)) : XdmSequence.Empty;
        }

        var result = default(XdmSequence);
        var status = CastStatus.NotAllowed;
        if (value.Count == 1)
        {
            try
            {
                status = _plan.TryCast(value, context, out result);
            }
            catch (XPathException exception) when (_castable && exception.Diagnostic.Kind != XPathErrorKind.Engine)
            {
                // The casts of members and fields raise their errors.
            }
        }

        if (_castable)
        {
            return XdmSequence.Create(XdmItem.FromBoolean(status == CastStatus.Ok));
        }

        return status == CastStatus.Ok
            ? result
            : throw XPathErrors.Exception(status.ToErrorCode(), _location.Offset, _location.Length);
    }
}
