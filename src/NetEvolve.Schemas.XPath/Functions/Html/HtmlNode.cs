namespace NetEvolve.Schemas.XPath.Functions.Html;

using System.Collections.Generic;

/// <summary>The kind of a node of the intermediate tree that the HTML parser builds.</summary>
internal enum HtmlNodeKind
{
    /// <summary>The document node.</summary>
    Document,

    /// <summary>An element.</summary>
    Element,

    /// <summary>A text node.</summary>
    Text,

    /// <summary>A comment.</summary>
    Comment,
}

/// <summary>An attribute of a start tag: the name as the parser holds it, the prefix and namespace of an adjusted foreign attribute, and the value.</summary>
internal readonly struct HtmlAttribute
{
    /// <summary>Initializes a new instance of the <see cref="HtmlAttribute"/> struct.</summary>
    /// <param name="name">The local name; for an attribute that is not adjusted, the name as written, in lower case.</param>
    /// <param name="prefix">The prefix of an adjusted foreign attribute, empty for none.</param>
    /// <param name="namespaceUri">The namespace of an adjusted foreign attribute, empty for none.</param>
    /// <param name="value">The value.</param>
    internal HtmlAttribute(string name, string prefix, string namespaceUri, string value)
    {
        Name = name;
        Prefix = prefix;
        NamespaceUri = namespaceUri;
        Value = value;
    }

    /// <summary>Gets the local name.</summary>
    internal string Name { get; }

    /// <summary>Gets the prefix, empty for none.</summary>
    internal string Prefix { get; }

    /// <summary>Gets the namespace, empty for none.</summary>
    internal string NamespaceUri { get; }

    /// <summary>Gets the value.</summary>
    internal string Value { get; }
}

/// <summary>A node of the intermediate tree: a plain mutable tree, because foster parenting and the adoption agency algorithm move nodes.</summary>
internal sealed class HtmlNode
{
    /// <summary>Initializes a new instance of the <see cref="HtmlNode"/> class.</summary>
    /// <param name="kind">The kind.</param>
    internal HtmlNode(HtmlNodeKind kind) => Kind = kind;

    /// <summary>Gets the kind.</summary>
    internal HtmlNodeKind Kind { get; }

    /// <summary>Gets or sets the local name of an element.</summary>
    internal string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the namespace of an element.</summary>
    internal string NamespaceUri { get; set; } = HtmlNames.Html;

    /// <summary>Gets or sets the text of a text node or the data of a comment.</summary>
    internal string Text { get; set; } = string.Empty;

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
        var index = reference is null ? -1 : Children.IndexOf(reference);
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
            _ = parent.Children.Remove(this);
            Parent = null;
        }
    }
}
