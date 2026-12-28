namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>The template rules that a streamed document is dispatched to, node by node (#2509).</summary>
internal interface IXsltStreamedRules
{
    /// <summary>Chooses the rule for a node of which the ancestors and, for an element, the start tag are known.</summary>
    /// <param name="node">The node.</param>
    /// <param name="rule">The matching rule, or <see langword="null"/> for the built-in rule.</param>
    /// <param name="subtree">Whether the rule needs the whole subtree of the node.</param>
    QueryStatus TryChoose(in XPathNode node, out XsltMatchRule? rule, out bool subtree);

    /// <summary>Runs the rule over a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="position">The position of the node among those that templates are applied to.</param>
    /// <param name="rule">The rule of <see cref="TryChoose"/>.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="children">
    /// For an element without its subtree, applies the templates to its children; the arguments are the position before the first
    /// one and the sink.
    /// </param>
    QueryStatus TryRun(
        in XPathNode node,
        int position,
        XsltMatchRule? rule,
        ISequenceSink sink,
        Func<int, ISequenceSink, QueryStatus>? children
    );
}
