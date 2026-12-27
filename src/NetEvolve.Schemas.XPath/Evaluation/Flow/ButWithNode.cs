namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of the <c>but with</c> operator (XPath 4.0): a map with the entries of the left map, where the entries of the
/// right map replace those with the same key.
/// </summary>
/// <remarks>
/// A left operand that is a record of a labeled record type gives a record of the same type: its fixed fields are left out, the
/// entries of the right map replace the others, and the result is coerced to the type, which checks the entries, supplies the fixed fields,
/// and checks the integrity constraint. A plain map is not coerced to any type. An operand that is not exactly one map is XPTY0004.
/// </remarks>
internal sealed class ButWithNode : ExecutableNode
{
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;

    /// <summary>Initializes a new instance of the <see cref="ButWithNode"/> class.</summary>
    /// <param name="left">The map to start from.</param>
    /// <param name="right">The map whose entries win.</param>
    /// <exception cref="System.ArgumentNullException">An operand is <see langword="null"/>.</exception>
    public ButWithNode(ExecutableNode left, ExecutableNode right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        _left = left;
        _right = right;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">An operand is not exactly one map (XPTY0004) or an evaluated operand raises an error.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var target = ReadMap(_left.Evaluate(context));
        var source = ReadMap(_right.Evaluate(context));
        var label = target.Label;

        // The fixed fields of a record are not carried over: the coercion to its label supplies them again.
        if (label is not null)
        {
            foreach (var field in label.Fields)
            {
                if (field.IsFixed)
                {
                    target = target.Remove(XdmItem.FromString(field.Name));
                }
            }
        }

        foreach (var entry in source.Entries())
        {
            target = target.Put(entry.Key, entry.Value);
        }

        return (
            label is null ? target : label.Coerce(target, context.Annotations, context.Limits, context)
        ).ToSequence();
    }

    private static XdmMap ReadMap(in XdmSequence value) =>
        XdmMap.TryRead(value, out var map) ? map! : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
