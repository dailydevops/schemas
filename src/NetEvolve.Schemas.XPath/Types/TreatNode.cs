namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of <c>E treat as T</c> (XPath 2.0, 3.10.5): the operand unchanged, or XPDY0050.</summary>
/// <remarks>The type of a node is read from the annotation source of the evaluation context, which is untyped unless a schema-aware consumer sets one.</remarks>
internal sealed class TreatNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly SequenceTypeMatcher _type;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="TreatNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="type">The sequence type.</param>
    /// <param name="location">The location of the expression, reported with XPDY0050.</param>
    public TreatNode(ExecutableNode operand, SequenceTypeMatcher type, SourceSpan location)
    {
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(type);

        _operand = operand;
        _type = type;
        _location = location;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The operand does not match the sequence type (XPDY0050).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand.Evaluate(context);
        return _type.Matches(value, context.Annotations)
            ? value
            : throw XPathErrors.Exception(XPathErrorCodes.XPDY0050, _location.Offset, _location.Length);
    }
}
