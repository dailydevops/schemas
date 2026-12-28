namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Construction.Core;

/// <summary>A node of a direct constructor that a parent element emits inline into its own tree: a nested element, comment, or processing instruction.</summary>
internal abstract class DirectNestedNode : ExecutableNode
{
    /// <summary>Writes the node to the sink of the tree that is being built.</summary>
    /// <param name="sink">The construction sink.</param>
    /// <param name="context">The evaluation context.</param>
    internal abstract void Emit(XQueryConstructionSink sink, XPathEvaluationContext context);
}
