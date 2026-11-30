namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>The Schematron <c>name</c> without <c>path</c>: pushes the lexical name of the context node, or nothing for a node without a name.</summary>
internal sealed class InlineNameExecutable : XsltExecutable
{
    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        var node = frame.Focus.Node;
        var tree = node.Node.Tree;
        if (
            tree is null
            || node.Kind is not (XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.ProcessingInstruction)
        )
        {
            return QueryStatus.Ok;
        }

        var name = node.Node.Name;
        if (node.Kind != XdmNodeKind.ProcessingInstruction && !name.Prefix.IsEmpty)
        {
            sink.Text(tree.Names.GetString(name.Prefix).AsSpan());
            sink.Text(":".AsSpan());
        }

        if (!name.Local.IsEmpty)
        {
            sink.Text(tree.Names.GetString(name.Local).AsSpan());
        }

        return QueryStatus.Ok;
    }
}
