namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System.Globalization;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The untyped annotation source plus the result trees of <c>fn:analyze-string</c>, whose <c>nr</c> attributes are
/// <c>xs:positiveInteger</c> and whose elements are not <c>xs:untyped</c> (Functions and Operators 3.1, 5.6.5). Internal to
/// that function: no other node is annotated, and a host-supplied typed document takes precedence over this source.
/// </summary>
internal sealed class AnalyzeStringAnnotationSource : IXdmTypeAnnotationSource
{
    private static readonly ConditionalWeakTable<XmlTree, object> ResultTrees = new();

    private AnalyzeStringAnnotationSource() { }

    /// <summary>Gets the shared instance.</summary>
    public static AnalyzeStringAnnotationSource Instance { get; } = new();

    /// <summary>Registers a result tree of <c>fn:analyze-string</c>.</summary>
    /// <param name="tree">The tree.</param>
    public static void Register(XmlTree tree) => ResultTrees.Add(tree, tree);

    /// <inheritdoc />
    public XdmTypeId GetTypeAnnotation(in XPathNode node)
    {
        if (node.Tree is { } tree && ResultTrees.TryGetValue(tree, out _))
        {
            switch (node.Kind)
            {
                case XdmNodeKind.Attribute:
                    return XdmTypes.Get("positiveInteger");
                case XdmNodeKind.Element:
                    return XdmTypes.Get("anyType");
            }
        }

        return node.TypeAnnotation;
    }

    /// <inheritdoc />
    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
    {
        if (
            node.Kind == XdmNodeKind.Attribute
            && node.Tree is { } tree
            && ResultTrees.TryGetValue(tree, out _)
            && long.TryParse(
                node.StringValue(),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number
            )
        )
        {
            typedValue = XdmItem.FromInteger(number);
            return true;
        }

        typedValue = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
    {
        if (TryGetTypedValue(node, out var typed))
        {
            values = XdmSequence.Create(typed);
            return true;
        }

        values = XdmSequence.Empty;
        return false;
    }

    /// <inheritdoc />
    public bool HasTypedValue(in XPathNode node) => true;

    /// <inheritdoc />
    public bool IsNilled(in XPathNode node) => false;
}
