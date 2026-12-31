namespace NetEvolve.Schemas.XPath.Functions.Html;

using System.Collections.Generic;
using System.Text;

/// <summary>A node of the intermediate tree: a plain mutable tree, because foster parenting and the adoption agency algorithm move nodes.</summary>
internal sealed class HtmlNode
{
    /// <summary>Initializes a new instance of the <see cref="HtmlNode"/> class.</summary>
    /// <param name="kind">The kind.</param>
    internal HtmlNode(HtmlNodeKind kind) => Kind = kind;

    private StringBuilder? _text;

    /// <summary>Gets the kind.</summary>
    internal HtmlNodeKind Kind { get; }

    /// <summary>Appends characters to a text node; the characters of one run never copy the text that is there.</summary>
    /// <param name="data">The characters.</param>
    internal void AppendText(string data) => (_text ??= new StringBuilder()).Append(data);

    /// <summary>Gets or sets the local name of an element.</summary>
    internal string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the namespace of an element.</summary>
    internal string NamespaceUri { get; set; } = HtmlNames.Html;

    /// <summary>Gets or sets the text of a text node or the data of a comment.</summary>
    internal string Text
    {
        get => _text is null ? string.Empty : _text.ToString();
        set => _text = new StringBuilder(value);
    }

    /// <summary>Gets or sets the parent, <see langword="null"/> for a node that is not in a tree.</summary>
    internal HtmlNode? Parent { get; set; }

    /// <summary>Gets the attributes of an element.</summary>
    internal List<HtmlAttribute> Attributes { get; } = [];

    /// <summary>Gets the children.</summary>
    internal List<HtmlNode> Children { get; } = [];

    /// <summary>Gets a value indicating whether this is an element of the given name in the HTML namespace.</summary>
    /// <param name="name">The local name.</param>
    /// <returns><see langword="true"/> for such an element.</returns>
    internal bool IsHtml(string name) => Kind == HtmlNodeKind.Element && NamespaceUri == HtmlNames.Html && Name == name;

    /// <summary>Appends a child, taking it out of its present parent first.</summary>
    /// <param name="child">The child.</param>
    internal void Append(HtmlNode child)
    {
        child.Detach();
        child.Parent = this;
        Children.Add(child);
    }

    /// <summary>Inserts a child before a reference child, taking it out of its present parent first.</summary>
    /// <param name="child">The child.</param>
    /// <param name="reference">A child of this node, <see langword="null"/> to append.</param>
    internal void InsertBefore(HtmlNode child, HtmlNode? reference)
    {
        child.Detach();
        var index = reference is null ? -1 : Children.LastIndexOf(reference);
        child.Parent = this;
        if (index < 0)
        {
            Children.Add(child);
        }
        else
        {
            Children.Insert(index, child);
        }
    }

    /// <summary>Takes the node out of its parent.</summary>
    internal void Detach()
    {
        if (Parent is { } parent)
        {
            var index = parent.Children.LastIndexOf(this);
            if (index >= 0)
            {
                parent.Children.RemoveAt(index);
            }

            Parent = null;
        }
    }
}
