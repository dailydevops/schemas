namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of <c>E instance of T</c> (XPath 2.0, 3.10.1): a single boolean.</summary>
/// <remarks>The type of a node is read from the annotation source of the evaluation context, which is untyped unless a schema-aware consumer sets one.</remarks>
internal sealed class InstanceOfNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly SequenceTypeMatcher _type;

    /// <summary>Initializes a new instance of the <see cref="InstanceOfNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="type">The sequence type.</param>
    public InstanceOfNode(ExecutableNode operand, SequenceTypeMatcher type)
    {
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(type);

        _operand = operand;
        _type = type;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand.Evaluate(context);
        return XdmSequence.Create(XdmItem.FromBoolean(_type.Matches(value, context.Annotations)));
    }
}
