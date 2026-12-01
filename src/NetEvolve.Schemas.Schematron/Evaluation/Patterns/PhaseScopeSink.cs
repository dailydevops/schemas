namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A push-only sink that collects the nodes a <c>phase/@from</c> expression selects; atomic items and text are ignored.</summary>
internal sealed class PhaseScopeSink : ISequenceSink
{
    /// <summary>Gets the selected nodes.</summary>
    internal HashSet<XmlNode> Nodes { get; } = [];

    /// <inheritdoc />
    public SequenceSinkKind Kind => SequenceSinkKind.Items;

    /// <inheritdoc />
    public IXmlSink Content => throw new InvalidOperationException("Only a tree sink has content.");

    /// <inheritdoc />
    public void Item(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            _ = Nodes.Add(node.Node);
        }
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text) { }

    /// <inheritdoc />
    public IXmlSink BeginTree() =>
        throw new InvalidOperationException("A node selection never builds a temporary tree.");

    /// <inheritdoc />
    public XdmItem EndTree(IXmlSink tree) =>
        throw new InvalidOperationException("A node selection never builds a temporary tree.");
}
