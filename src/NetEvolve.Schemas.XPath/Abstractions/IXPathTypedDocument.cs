namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A document whose nodes carry type annotations and typed values, for example the annotated tree of a schema validation; the host hands it to an evaluation through <see cref="XPathEvaluationContext.TypedDocument"/>.</summary>
/// <remarks>
/// <para>
/// An evaluation with a typed document atomizes with the typed values (<c>fn:data</c>, operators, and casts), and <c>instance of</c> and
/// <c>treat as</c> test the annotated type, including types derived from the tested one. A node the document does not annotate, and a
/// node of another tree, keeps its untyped default. The implementation is read-only and thread-safe, because the evaluation calls it for every
/// atomized node.
/// </para>
/// <para>Limitation: the typed document supplies annotations only; it supplies no element or attribute declarations, so <c>schema-element()</c> and <c>schema-attribute()</c> stay outside it (#2307).</para>
/// </remarks>
public interface IXPathTypedDocument
{
    /// <summary>Looks up the type annotation of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="type">The annotated type, <see cref="XdmTypeId.Untyped"/> for an element or <see cref="XdmTypeId.UntypedAtomic"/> for an attribute when the node is not annotated.</param>
    /// <returns><see langword="true"/> when the document annotates the node.</returns>
    bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type);

    /// <summary>Looks up the typed value of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="typedValue">The typed value: no item for a nilled element or empty content, several items for a list type; empty when the node is not annotated.</param>
    /// <returns><see langword="true"/> when the node has a typed value in this document; otherwise the untyped default applies.</returns>
    bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue);

    /// <summary>Determines whether a node has a typed value.</summary>
    /// <param name="node">The node.</param>
    /// <returns><see langword="false"/> for an annotated element with element-only content, whose atomization is an error (FOTY0012); otherwise <see langword="true"/>.</returns>
    bool HasTypedValue(in XPathNode node);

    /// <summary>Gets the <c>nilled</c> property of a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns><see langword="true"/> when the node is a nilled element.</returns>
    bool IsNilled(in XPathNode node);
}
