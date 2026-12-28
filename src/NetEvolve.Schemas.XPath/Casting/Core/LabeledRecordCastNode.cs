namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of <c>E cast as T</c> and <c>E castable as T</c> for a labeled record type <c>T</c> (XPath 4.0, Casting to a Labeled Record Type).
/// </summary>
/// <remarks>
/// The operand is not atomized: it must be one map, which may be a record. The empty sequence gives the empty sequence with the optional marker
/// and XPTY0004 without it. <c>castable as</c> is <see langword="false"/> where the cast raises an error.
/// </remarks>
internal sealed class LabeledRecordCastNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly LabeledRecordType _type;
    private readonly bool _allowsEmpty;
    private readonly SourceSpan _location;
    private readonly bool _castable;

    /// <summary>Initializes a new instance of the <see cref="LabeledRecordCastNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="type">The target type.</param>
    /// <param name="allowsEmpty">Whether the optional marker is present.</param>
    /// <param name="location">The location of the expression, reported with a dynamic error.</param>
    /// <param name="castable">Whether the node is <c>castable as</c>, which returns a boolean instead of the record.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="operand"/> or <paramref name="type"/> is <see langword="null"/>.</exception>
    public LabeledRecordCastNode(
        ExecutableNode operand,
        LabeledRecordType type,
        bool allowsEmpty,
        SourceSpan location,
        bool castable
    )
    {
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(type);

        _operand = operand;
        _type = type;
        _allowsEmpty = allowsEmpty;
        _location = location;
        _castable = castable;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The cast fails (XPTY0004, XPDY0157, or the casting error of a field value).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand.Evaluate(context);
        if (!_castable)
        {
            return Cast(value, context);
        }

        try
        {
            _ = Cast(value, context);
            return XdmSequence.Create(XdmItem.FromBoolean(true));
        }
        catch (XPathException)
        {
            return XdmSequence.Create(XdmItem.FromBoolean(false));
        }
    }

    private XdmSequence Cast(in XdmSequence value, XPathEvaluationContext context)
    {
        if (value.Count == 0 && _allowsEmpty)
        {
            return XdmSequence.Empty;
        }

        return value.Count == 1 && XdmMap.TryRead(value, out var map)
            ? _type.Cast(map!, context.Annotations, context.Limits, context).ToSequence()
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
    }
}
