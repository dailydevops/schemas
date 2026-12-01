namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Collects the nodes a <c>visit-each</c> expression selects; a value that is not a node selects nothing.</summary>
internal sealed class VisitSink : ISequenceSink
{
    /// <summary>Gets the selected nodes in the order of the selection.</summary>
    internal List<XPathNode> Nodes { get; } = [];

    /// <inheritdoc />
    public SequenceSinkKind Kind => SequenceSinkKind.Items;

    /// <inheritdoc />
    public IXmlSink Content => throw new InvalidOperationException("Only a tree sink has content.");

    /// <inheritdoc />
    public void Item(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            Nodes.Add(node);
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
