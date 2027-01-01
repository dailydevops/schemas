#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Construction.Namespace;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The evaluation of a computed namespace constructor (XQuery 3.0, section 3.9.3.7): it evaluates the prefix, then the URI, and builds a namespace
/// node with a new identity, so the lowering registers no constant for it.
/// </summary>
internal sealed class ComputedNamespaceNode : ExecutableNode
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private readonly string? _literalPrefix;
    private readonly ExecutableNode? _prefix;
    private readonly ExecutableNode _uri;
    private readonly SourceSpan _location;
    private readonly bool _anyUriPrefix;

    /// <summary>Initializes a new instance of the <see cref="ComputedNamespaceNode"/> class.</summary>
    /// <param name="literalPrefix">The prefix written as an NCName, or <see langword="null"/>.</param>
    /// <param name="prefix">The prefix expression, or <see langword="null"/>.</param>
    /// <param name="uri">The URI expression.</param>
    /// <param name="location">The location reported for an error.</param>
    /// <param name="anyUriPrefix">Whether a prefix of type <c>xs:anyURI</c> is the name (XQuery 4.0 coerces the prefix expression like the name of the other constructors).</param>
    public ComputedNamespaceNode(
        string? literalPrefix,
        ExecutableNode? prefix,
        ExecutableNode uri,
        SourceSpan location,
        bool anyUriPrefix = false
    )
    {
        _anyUriPrefix = anyUriPrefix;
        _literalPrefix = literalPrefix;
        _prefix = prefix;
        _uri = uri;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The prefix first, then the URI.
        var prefix = _literalPrefix ?? ComputePrefix(_prefix!.Evaluate(context), context);
        var uri = ComputeUri(_uri.Evaluate(context), context);
        CheckBinding(prefix, uri);

        _ = context.WorkBudget?.Charge(1);
        var names = new SpanInterningNameTable(100_000);
        using var builder = new XmlTreeBuilder(names, null, false);
        builder.NamespaceDeclaration(names.Intern(prefix.AsSpan()), names.Intern(uri.AsSpan()));
        var node = new XmlNode(builder.Complete(), 0);
        return XdmSequence.Create(XdmItem.FromNode(new XPathNode(node)));
    }

    // The prefix: an NCName, or the zero-length string or empty sequence for the default namespace; it is not trimmed.
    private string ComputePrefix(XdmSequence value, XPathEvaluationContext context)
    {
        var atoms = XPathAtomization.Atomize(value, context.Annotations);
        // The empty sequence names no prefix, as the zero-length string does: the default namespace.
        if (atoms.Count == 0)
        {
            return string.Empty;
        }

        if (atoms.Count != 1)
        {
            throw TypeError();
        }

        var item = atoms[0];
        string prefix;
        if (item.Kind == XdmItemKind.QName)
        {
            // A QName without a namespace is accepted as a name, as a name expression of the other constructors accepts it.
            _ = item.TryGetQName(out var qname);
            if (!string.IsNullOrEmpty(qname!.Name.NamespaceName) || qname.Prefix is { Length: > 0 })
            {
                throw TypeError();
            }

            prefix = qname.Name.LocalName;
        }
        else if (
            item.Kind is XdmItemKind.XsString or XdmItemKind.UntypedAtomic
            || (_anyUriPrefix && item.Kind == XdmItemKind.AnyUri)
        )
        {
            prefix = AtomicText(item);
        }
        else
        {
            throw TypeError();
        }

        return prefix.Length != 0 && !XmlNames.IsNCName(prefix.AsSpan())
            ? throw Error("XQDY0074", $"'{prefix}' is not an NCName.")
            : prefix;
    }

    // The URI: the empty sequence is the zero-length string; otherwise one string, untyped atomic, or URI value.
    private string ComputeUri(XdmSequence value, XPathEvaluationContext context)
    {
        var atoms = XPathAtomization.Atomize(value, context.Annotations);
        if (atoms.Count == 0)
        {
            return string.Empty;
        }

        if (atoms.Count != 1)
        {
            throw TypeError();
        }

        var item = atoms[0];
        return item.Kind is XdmItemKind.XsString or XdmItemKind.UntypedAtomic or XdmItemKind.AnyUri
            ? AtomicText(item)
            : throw TypeError();
    }

    private string AtomicText(XdmItem item)
    {
        string? text;
        if (item.Kind == XdmItemKind.XsString)
        {
            _ = item.TryGetString(out text);
        }
        else if (item.Kind == XdmItemKind.UntypedAtomic)
        {
            _ = item.TryGetUntypedAtomic(out text);
        }
        else if (
            CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var cast) == CastStatus.Ok
            && cast.TryGetString(out text)
        )
        {
            // Converted through the casting table.
        }
        else
        {
            throw TypeError();
        }

        return text!;
    }

    // A namespace constructor cannot bind xmlns, the xml prefix to another URI, a reserved URI, or a prefix to the empty URI (XQDY0101).
    private void CheckBinding(string prefix, string uri)
    {
        if (
            string.Equals(prefix, "xmlns", StringComparison.Ordinal)
            || string.Equals(uri, XmlnsNamespace, StringComparison.Ordinal)
            || (prefix.Length != 0 && uri.Length == 0)
            || (
                string.Equals(prefix, "xml", StringComparison.Ordinal)
                != string.Equals(uri, XmlNamespace, StringComparison.Ordinal)
            )
        )
        {
            throw Error(
                "XQDY0101",
                $"The namespace node for the prefix '{prefix}' and the URI '{uri}' is not allowed."
            );
        }
    }

    private XPathException TypeError() =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);

    private XPathException Error(string code, string message) =>
        XQueryErrors.CreateException(code, message, _location.Offset, _location.Length);
}
