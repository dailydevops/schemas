namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The sink of the body of <c>xsl:try</c> (XSLT 3.0 section 8.3, rollback of output): it keeps every pushed item and text in order and
/// pushes them into the destination only when <see cref="Replay"/> is called, so a body that fails leaves the destination untouched.
/// Temporary trees are built by the destination, which owns the name table, and become items when they are pushed.
/// </summary>
/// <remarks>
/// The sink has no tree of its own, so a destination of kind <see cref="SequenceSinkKind.Tree"/> is seen as an item sink: elements of
/// the body are built as temporary trees and copied into the destination on replay, and an attribute node is replayed into the
/// enclosing element like any other node. A text destination stays a text sink.
/// </remarks>
internal sealed class RecordingSink : ISequenceSink
{
    private readonly ISequenceSink _destination;
    private readonly List<(XdmItem Item, string? Text)> _pushes = [];

    /// <summary>Initializes a new instance of the <see cref="RecordingSink"/> class.</summary>
    /// <param name="destination">The sink that receives the pushes on <see cref="Replay"/>.</param>
    internal RecordingSink(ISequenceSink destination)
    {
        ArgumentNullException.ThrowIfNull(destination);

        _destination = destination;
    }

    /// <inheritdoc />
    public SequenceSinkKind Kind =>
        _destination.Kind == SequenceSinkKind.Text ? SequenceSinkKind.Text : SequenceSinkKind.Items;

    /// <inheritdoc />
    public IXmlSink Content => throw new InvalidOperationException("Only a tree sink has content.");

    /// <inheritdoc />
    public void Item(in XdmItem item) => _pushes.Add((item, null));

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text)
    {
        if (!text.IsEmpty)
        {
            _pushes.Add((default, text.ToString()));
        }
    }

    /// <inheritdoc />
    public IXmlSink BeginTree() => _destination.BeginTree();

    /// <inheritdoc />
    public XdmItem EndTree(IXmlSink tree) => _destination.EndTree(tree);

    /// <summary>Pushes everything that was recorded into the destination, in order.</summary>
    internal void Replay()
    {
        foreach (var (item, text) in _pushes)
        {
            if (text is null)
            {
                _destination.Item(in item);
            }
            else
            {
                _destination.Text(text.AsSpan());
            }
        }

        _pushes.Clear();
    }
}
