namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of the <c>otherwise</c> operator (XPath 4.0): the value of the first operand when it is not empty, else the value of the
/// second operand, which is evaluated only in that case.
/// </summary>
internal sealed class OtherwiseNode : ExecutableNode
{
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;

    /// <summary>Initializes a new instance of the <see cref="OtherwiseNode"/> class.</summary>
    /// <param name="left">The first operand.</param>
    /// <param name="right">The operand used when the first one is empty.</param>
    /// <exception cref="System.ArgumentNullException">An operand is <see langword="null"/>.</exception>
    public OtherwiseNode(ExecutableNode left, ExecutableNode right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        _left = left;
        _right = right;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">An evaluated operand raises an error.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var first = _left.Evaluate(context);
        return first.IsEmpty ? _right.Evaluate(context) : first;
    }
}
