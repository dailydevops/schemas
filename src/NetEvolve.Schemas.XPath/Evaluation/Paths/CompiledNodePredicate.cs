namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Evaluation.Axes;

/// <summary>
/// A predicate that is decided for a candidate node without entering a focus and without a result sequence (#999). The node tests of its
/// operand paths are bound once for each tree, into one span that the path walk keeps on the stack.
/// </summary>
internal abstract class CompiledNodePredicate
{
    /// <summary>Gets the number of node tests of the operands, which <see cref="Bind"/> binds.</summary>
    public abstract int OperandSteps { get; }

    /// <summary>Binds the node tests of the operands to the name table of a tree.</summary>
    /// <param name="names">The name table.</param>
    /// <param name="matchers">The matchers, one for each step of the operands, <see cref="OperandSteps"/> in all.</param>
    public abstract void Bind(XmlNameTable names, Span<XPathNodeMatcher> matchers);
}
