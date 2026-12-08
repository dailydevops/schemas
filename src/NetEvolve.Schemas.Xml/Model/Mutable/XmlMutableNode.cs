namespace NetEvolve.Schemas.Xml.Model.Mutable;

/// <summary>The base type of the nodes of an <see cref="XmlMutableDocument"/>.</summary>
/// <remarks>A node belongs to one document for its whole life; it never aliases a node of an immutable tree.</remarks>
public abstract class XmlMutableNode
{
    private protected XmlMutableNode(XmlMutableDocument document) => Document = document;

    /// <summary>Gets the document that created this node.</summary>
    public XmlMutableDocument Document { get; }

    /// <summary>Gets the parent element, or <see langword="null"/> for a root element and for a node that was removed.</summary>
    public XmlMutableElement? Parent { get; internal set; }

    /// <summary>Detaches this node and its subtree from its parent; the root is detached from the document.</summary>
    /// <remarks>A node that is already detached stays detached. A detached node can still be edited, but its edits do not reach the document.</remarks>
    public void Remove()
    {
        if (Parent is { } parent)
        {
            _ = parent.Children.Remove(this);
            Parent = null;
        }
        else if (ReferenceEquals(Document.Root, this))
        {
            Document.ClearRoot();
        }
    }
}
