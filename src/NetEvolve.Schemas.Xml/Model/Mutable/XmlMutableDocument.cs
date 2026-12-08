#pragma warning disable CA1054, CA1056 // Approved shape (#406): namespace URIs are strings, like the XmlNameTable they are interned into.
namespace NetEvolve.Schemas.Xml.Model.Mutable;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>A mutable XML document that is edited in place and converted into an immutable <see cref="XmlDocumentTree"/>.</summary>
/// <remarks>
/// <para>
/// The immutable arena of <see cref="XmlDocumentTree"/> stays as it is: it is thread-safe and its row index is the document-order key.
/// This type is the separate model for editing. Build one from scratch or copy a tree with <see cref="FromTree"/>, edit it through
/// <see cref="XmlMutableElement"/>, and call <see cref="Freeze"/> to get a snapshot that every consumer of the immutable model accepts.
/// </para>
/// <para>
/// The document keeps one root element. Names are stored as strings and interned by the <see cref="XmlTreeBuilder"/> during
/// <see cref="Freeze"/>, so the builder stays the only construction path of an immutable tree. Edits are bounded by the
/// <see cref="XmlReaderLimits"/> of the document, so it cannot build a tree that the reader would refuse for depth, attribute
/// count, or text length. A tree that is built this way has no source positions.
/// </para>
/// <para>Limitation: <see cref="FromTree"/> copies the root element and its content; comments and processing instructions outside it, the XML declaration, and the document type declaration are not kept. The type is not thread-safe.</para>
/// </remarks>
public sealed class XmlMutableDocument
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Initializes a new instance of the <see cref="XmlMutableDocument"/> class without a root element.</summary>
    /// <param name="limits">The limits that bound edits; <see langword="null"/> selects <see cref="XmlReaderLimits.Default"/>.</param>
    public XmlMutableDocument(XmlReaderLimits? limits = null) => Limits = limits ?? XmlReaderLimits.Default;

    /// <summary>Gets the limits that bound edits.</summary>
    public XmlReaderLimits Limits { get; }

    /// <summary>Gets the root element, or <see langword="null"/> when there is none.</summary>
    public XmlMutableElement? Root { get; private set; }

    /// <summary>Copies an immutable tree; the tree is not changed.</summary>
    /// <param name="tree">The tree whose first element becomes the root.</param>
    /// <param name="limits">The limits that bound edits and the copy; <see langword="null"/> selects <see cref="XmlReaderLimits.Default"/>.</param>
    /// <returns>The mutable document; it has no root when the tree has no element.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
    /// <exception cref="XmlParseException">The copy exceeds one of <paramref name="limits"/>.</exception>
    public static XmlMutableDocument FromTree(XmlDocumentTree tree, XmlReaderLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var document = new XmlMutableDocument(limits);
        var start = tree.Document;
        if (start.Kind == XmlNodeKind.Document)
        {
            start = start.FirstChild;
            while (!start.IsEmpty && start.Kind != XmlNodeKind.Element)
            {
                start = start.NextSibling;
            }
        }

        if (start.IsEmpty || start.Kind != XmlNodeKind.Element)
        {
            return document;
        }

        var names = tree.Names;
        var root = document.SetRoot(
            names.GetString(start.Name.Local),
            NullIfEmpty(names.GetString(start.Name.NamespaceUri)),
            NullIfEmpty(names.GetString(start.Name.Prefix))
        );
        CopyAttributes(start, root, names);

        var pending = new Stack<(XmlNode Source, XmlMutableElement Target)>();
        pending.Push((start, root));
        while (pending.Count > 0)
        {
            var (source, target) = pending.Pop();
            for (var child = source.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                switch (child.Kind)
                {
                    case XmlNodeKind.Element:
                        var copy = target.AppendElement(
                            names.GetString(child.Name.Local),
                            NullIfEmpty(names.GetString(child.Name.NamespaceUri)),
                            NullIfEmpty(names.GetString(child.Name.Prefix))
                        );
                        CopyAttributes(child, copy, names);
                        pending.Push((child, copy));
                        break;
                    case XmlNodeKind.Text:
                        target.AppendText(child.StringValue);
                        break;
                    case XmlNodeKind.Comment:
                        target.Children.Add(
                            new XmlMutableLeaf(document, XmlLeafKind.Comment, string.Empty, child.StringValue)
                            {
                                Parent = target,
                            }
                        );
                        break;
                    default:
                        target.Children.Add(
                            new XmlMutableLeaf(
                                document,
                                XmlLeafKind.ProcessingInstruction,
                                names.GetString(child.Name.Local),
                                child.StringValue
                            )
                            {
                                Parent = target,
                            }
                        );
                        break;
                }
            }
        }

        return document;
    }

    /// <summary>Creates the root element and replaces the current root, which is detached.</summary>
    /// <param name="localName">The local name, an NCName.</param>
    /// <param name="namespaceUri">The namespace URI, or <see langword="null"/> for none.</param>
    /// <param name="prefix">The prefix hint, or <see langword="null"/> for none; it needs a namespace URI.</param>
    /// <returns>The new root element.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A name part is not valid, or <paramref name="prefix"/> has no namespace URI.</exception>
    public XmlMutableElement SetRoot(string localName, string? namespaceUri = null, string? prefix = null)
    {
        var (ns, p) = XmlMutableNames.Validate(localName, namespaceUri, prefix);
        Root = new XmlMutableElement(this, localName, ns, p);
        return Root;
    }

    /// <summary>Builds an immutable snapshot of the document; later edits do not change it.</summary>
    /// <returns>The immutable tree, with a document node that holds the root element.</returns>
    /// <exception cref="InvalidOperationException">The document has no root element.</exception>
    /// <remarks>
    /// The tree is built through <see cref="XmlTreeBuilder"/>. Namespace declarations are derived: an element declares its binding
    /// where the in-scope binding differs, an unqualified element below a default namespace undeclares it, and a namespaced attribute
    /// without a usable prefix gets a generated one (<c>ns1</c>, <c>ns2</c>, and so on).
    /// </remarks>
    public XmlDocumentTree Freeze()
    {
        if (Root is not { } root)
        {
            throw new InvalidOperationException("The document has no root element.");
        }

        using var builder = new XmlTreeBuilder(trackPositions: false);
        builder.StartDocument(default);
        Emit(root, builder);
        builder.EndDocument();
        return builder.Complete();
    }

    internal void ClearRoot() => Root = null;

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private static void CopyAttributes(XmlNode source, XmlMutableElement target, XmlNameTable names)
    {
        for (var attribute = source.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            target.SetAttribute(
                names.GetString(attribute.Name.Local),
                attribute.StringValue,
                NullIfEmpty(names.GetString(attribute.Name.NamespaceUri)),
                NullIfEmpty(names.GetString(attribute.Name.Prefix))
            );
        }
    }

    private static void Emit(XmlMutableElement root, XmlTreeBuilder builder)
    {
        var scope = new List<(string Prefix, string Uri)>();
        var frames = new Stack<(XmlMutableElement Element, int Next, int Mark)>();
        frames.Push((root, 0, Open(root, builder, scope)));
        while (frames.Count > 0)
        {
            var (element, next, mark) = frames.Pop();
            if (next == element.Children.Count)
            {
                builder.EndElement(builder.Names.Intern(element.Prefix, element.LocalName, element.NamespaceUri));
                scope.RemoveRange(mark, scope.Count - mark);
                continue;
            }

            frames.Push((element, next + 1, mark));
            switch (element.Children[next])
            {
                case XmlMutableElement child:
                    frames.Push((child, 0, Open(child, builder, scope)));
                    break;
                case XmlMutableLeaf { Kind: XmlLeafKind.Text } text:
                    builder.Text(text.Value.ToString().AsSpan(), XmlTextKind.Text);
                    break;
                case XmlMutableLeaf { Kind: XmlLeafKind.Comment } comment:
                    builder.Comment(comment.Value.ToString().AsSpan());
                    break;
                case XmlMutableLeaf leaf:
                    builder.ProcessingInstruction(
                        builder.Names.Intern(leaf.Target.AsSpan()),
                        leaf.Value.ToString().AsSpan()
                    );
                    break;
            }
        }
    }

    // Starts the element, declares what its name and attributes need, and returns the scope mark to restore at its end.
    private static int Open(XmlMutableElement element, XmlTreeBuilder builder, List<(string Prefix, string Uri)> scope)
    {
        var mark = scope.Count;
        var names = builder.Names;
        var declared = new List<(string Prefix, string Uri)>();

        if (Lookup(scope, element.Prefix) != element.NamespaceUri)
        {
            declared.Add((element.Prefix, element.NamespaceUri));
            scope.Add((element.Prefix, element.NamespaceUri));
        }

        var attributes = new List<XmlName>(element.Attributes.Count);
        var counter = 0;
        foreach (var attribute in element.Attributes)
        {
            var prefix = attribute.Prefix;
            if (attribute.NamespaceUri.Length == 0)
            {
                prefix = string.Empty;
            }
            else if (string.Equals(attribute.NamespaceUri, XmlNamespace, StringComparison.Ordinal))
            {
                prefix = "xml";
            }
            else
            {
                if (prefix.Length == 0 || Lookup(scope, prefix) is { } bound && bound != attribute.NamespaceUri)
                {
                    prefix = FindPrefix(scope, attribute.NamespaceUri) ?? Generate(scope, ref counter);
                }

                if (Lookup(scope, prefix) != attribute.NamespaceUri)
                {
                    declared.Add((prefix, attribute.NamespaceUri));
                    scope.Add((prefix, attribute.NamespaceUri));
                }
            }

            attributes.Add(names.Intern(prefix, attribute.LocalName, attribute.NamespaceUri));
        }

        builder.StartElement(names.Intern(element.Prefix, element.LocalName, element.NamespaceUri), default);
        foreach (var (prefix, uri) in declared)
        {
            builder.NamespaceDeclaration(names.Intern(prefix.AsSpan()), names.Intern(uri.AsSpan()));
        }

        for (var i = 0; i < attributes.Count; i++)
        {
            builder.Attribute(attributes[i], element.Attributes[i].Value.AsSpan());
        }

        builder.EndAttributes();
        return mark;
    }

    // The URI that the prefix is bound to in the scope, or null when it is not bound; the default prefix is bound to the empty URI.
    private static string? Lookup(List<(string Prefix, string Uri)> scope, string prefix)
    {
        for (var i = scope.Count - 1; i >= 0; i--)
        {
            if (string.Equals(scope[i].Prefix, prefix, StringComparison.Ordinal))
            {
                return scope[i].Uri;
            }
        }

        return prefix.Length == 0 ? string.Empty : null;
    }

    private static string? FindPrefix(List<(string Prefix, string Uri)> scope, string uri)
    {
        for (var i = scope.Count - 1; i >= 0; i--)
        {
            var (prefix, bound) = scope[i];
            if (
                prefix.Length > 0
                && string.Equals(bound, uri, StringComparison.Ordinal)
                && string.Equals(Lookup(scope, prefix), uri, StringComparison.Ordinal)
            )
            {
                return prefix;
            }
        }

        return null;
    }

    private static string Generate(List<(string Prefix, string Uri)> scope, ref int counter)
    {
        while (true)
        {
            var candidate = "ns" + (++counter).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (Lookup(scope, candidate) is null)
            {
                return candidate;
            }
        }
    }
}
