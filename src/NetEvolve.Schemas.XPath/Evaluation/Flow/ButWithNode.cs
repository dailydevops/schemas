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
/// The left operand must be a record of a labeled record type; it gives a record of the same type: its fixed fields are left out, the
/// entries of the right map replace the others, and the result is coerced to the type, which checks the entries, supplies the fixed fields,
/// and checks the integrity constraint. A plain map has no label to coerce to, so it is XPTY0004, as is an operand that is not exactly one
/// map. A JNode operand is replaced by its value, as the coercion rules do for an operand whose required type is a map.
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
        var label = target.Label ?? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

        // The fixed fields of a record are not carried over: the coercion to its label supplies them again.
        foreach (var field in label.Fields)
        {
            if (field.IsFixed)
            {
                target = target.Remove(XdmItem.FromString(field.Name));
            }
        }

        foreach (var entry in source.Entries())
        {
            target = target.Put(entry.Key, entry.Value);
        }

        return label.Coerce(target, context.Annotations, context.Limits, context).ToSequence();
    }

    // A JNode is no map: the coercion rules replace it by its value, one level only.
    private static XdmMap ReadMap(in XdmSequence value) =>
        XdmMap.TryRead(value.Count == 1 && value[0].TryGetJNode(out var jnode) ? jnode.Value : value, out var map)
            ? map!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
