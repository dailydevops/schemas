namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Collects the references a <c>documents</c> expression yields (#388): the string value of a node together with the base URI of that
/// node, or the string of an atomic value without one. Only the sink of the pattern that has the attribute exists, so a schema without
/// <c>documents</c> allocates nothing for it.
/// </summary>
internal sealed class DocumentReferenceSink : ISequenceSink
{
    /// <summary>Gets the references in the order of the sequence.</summary>
    internal List<(string Reference, string? BaseUri)> References { get; } = [];

    /// <summary>Resolves a reference to its absolute form, which is the identity of the document within the run.</summary>
    /// <param name="reference">The reference as the expression yielded it.</param>
    /// <param name="baseUri">The base URI of the node that held it, or <see langword="null"/>.</param>
    /// <returns>The absolute URI, or the reference when it cannot be resolved.</returns>
    internal static string Resolve(string reference, string? baseUri)
    {
        ArgumentNullException.ThrowIfNull(reference);

        // RFC 3986 through UriReference, not System.Uri, so the result is the same on every target framework.
        return baseUri is not null && UriReference.Resolve(reference, baseUri).Uri is { } resolved
            ? resolved
            : reference;
    }

    /// <inheritdoc />
    public SequenceSinkKind Kind => SequenceSinkKind.Items;

    /// <inheritdoc />
    public IXmlSink Content => throw new InvalidOperationException("Only a tree sink has content.");

    /// <inheritdoc />
    public void Item(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            References.Add((node.Node.StringValue, node.Node.BaseUriString));
        }
        else if (item.TryGetString(out var text) && text is not null)
        {
            References.Add((text, null));
        }
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text) { }

    /// <inheritdoc />
    public IXmlSink BeginTree() =>
        throw new InvalidOperationException("A document reference list never builds a temporary tree.");

    /// <inheritdoc />
    public XdmItem EndTree(IXmlSink tree) =>
        throw new InvalidOperationException("A document reference list never builds a temporary tree.");
}
