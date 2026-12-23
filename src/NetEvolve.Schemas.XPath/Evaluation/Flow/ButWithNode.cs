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
/// Limitation: XPath declares no labeled record types, so the left operand is a plain map and no field is <c>%fixed</c>; the
/// result is not coerced to a record type. An operand that is not exactly one map is XPTY0004.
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
        foreach (var entry in source.Entries())
        {
            target = target.Put(entry.Key, entry.Value);
        }

        return target.ToSequence();
    }

    private static XdmMap ReadMap(in XdmSequence value) =>
        XdmMap.TryRead(value, out var map) ? map! : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
