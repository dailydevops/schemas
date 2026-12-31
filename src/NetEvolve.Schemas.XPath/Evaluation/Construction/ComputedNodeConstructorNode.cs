namespace NetEvolve.Schemas.XPath.Evaluation.Construction;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The evaluation of a computed constructor (XQuery 1.0, section 3.7.3, and XPath 4.0, section 4.12): it evaluates the name, then the content, and builds a new node on the
/// construction sink. Every evaluation creates a node with a new identity, so the node is never shared between evaluations and the optimizer
/// cannot fold it: the lowering registers no constant for it.
/// </summary>
internal sealed class ComputedNodeConstructorNode : ExecutableNode
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private readonly ComputedNodeKind _kind;
    private readonly ComputedName? _literal;
    private readonly ExecutableNode? _name;
    private readonly ExecutableNode? _content;
    private readonly XPathStaticContext _staticContext;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="ComputedNodeConstructorNode"/> class.</summary>
    /// <param name="kind">The kind of the constructor.</param>
    /// <param name="literal">The resolved literal name, or <see langword="null"/>.</param>
    /// <param name="name">The name expression, or <see langword="null"/>.</param>
    /// <param name="content">The content expression, or <see langword="null"/> for empty braces.</param>
    /// <param name="staticContext">The static context, which resolves the prefix of a computed name.</param>
    /// <param name="location">The location reported for an error.</param>
    public ComputedNodeConstructorNode(
        ComputedNodeKind kind,
        ComputedName? literal,
        ExecutableNode? name,
        ExecutableNode? content,
        XPathStaticContext staticContext,
        SourceSpan location
    )
    {
        _kind = kind;
        _literal = literal;
        _name = name;
        _content = content;
        _staticContext = staticContext;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The name first, then the content.
        var name = _literal ?? (_name is null ? null : ComputeName(_name.Evaluate(context), context));
        var content = _content?.Evaluate(context) ?? XdmSequence.Empty;
        try
        {
            var node = Build(name, content, context);
            return node is null ? XdmSequence.Empty : XdmSequence.Create(XdmItem.FromNode(new XPathNode(node.Value)));
        }
        catch (NodeConstructionException failure)
        {
            throw Translate(failure, context);
        }
    }

    private XmlNode? Build(ComputedName? name, XdmSequence content, XPathEvaluationContext context)
    {
        var names = new SpanInterningNameTable(100_000);
        if (_kind == ComputedNodeKind.Text)
        {
            return BuildText(names, content, context);
        }

        using var sink = new NodeConstructionSink(
            names,
            NodeConstructionOptions.Default,
            context,
            context.Limits.MaxSequenceSize
        );
        switch (_kind)
        {
            case ComputedNodeKind.Element:
                sink.StartElement(ToXmlName(sink, name!.Value));
                PushContent(sink, content);
                sink.EndElement();
                break;
            case ComputedNodeKind.Attribute:
                sink.Attribute(ToXmlName(sink, name!.Value), Join(content, context));
                break;
            case ComputedNodeKind.Document:
                sink.StartDocument();
                PushContent(sink, content);
                sink.EndDocument();
                break;
            case ComputedNodeKind.Comment:
                sink.Comment(Join(content, context));
                break;
            case ComputedNodeKind.Namespace:
                var uri = Join(content, context);
                CheckNamespace(name!.Value.LocalName, uri);
                sink.NamespaceNode(name.Value.LocalName, uri);
                break;
            default:
                sink.ProcessingInstruction(name!.Value.LocalName, Join(content, context));
                break;
        }

        return sink.Complete();
    }

    // A text constructor yields no node only when the content is the empty sequence; content that atomizes to the empty string yields a
    // zero-length text node (XQuery 1.0, 3.7.3.4).
    private XmlNode? BuildText(XmlNameTable names, XdmSequence content, XPathEvaluationContext context)
    {
        if (content.IsEmpty)
        {
            return null;
        }

        var text = Join(content, context);
        context.Charge(1);
        using var builder = new XmlTreeBuilder(names, null, false);
        if (text.Length == 0)
        {
            builder.EmptyText();
        }
        else
        {
            builder.Text(text.AsSpan(), XmlTextKind.Text);
        }

        return new XmlNode(builder.Complete(), 0);
    }

    private static void PushContent(NodeConstructionSink sink, XdmSequence content)
    {
        for (var i = 0; i < content.Count; i++)
        {
            sink.Item(content[i]);
        }
    }

    private static XmlName ToXmlName(NodeConstructionSink sink, ComputedName name) =>
        sink.Names.Intern((name.Prefix ?? string.Empty).AsSpan(), name.LocalName.AsSpan(), name.NamespaceUri.AsSpan());

    // The atomized content, each value as a string, joined by one space (sections 3.7.3.2, 3.7.3.4, 3.7.3.5, 3.7.3.6).
    private string Join(XdmSequence content, XPathEvaluationContext context)
    {
        if (content.IsEmpty)
        {
            return string.Empty;
        }

        var atoms = XPathAtomization.Atomize(content, context.Annotations);
        var builder = new StringBuilder();
        for (var i = 0; i < atoms.Count; i++)
        {
            if (i > 0)
            {
                _ = builder.Append(' ');
            }

            _ = builder.Append(AtomicText(atoms[i]));
        }

        return builder.ToString();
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

    // The name of an element or attribute constructor, or the target of a processing instruction, from the value of the name expression.
    private ComputedName ComputeName(XdmSequence value, XPathEvaluationContext context)
    {
        var atoms = XPathAtomization.Atomize(value, context.Annotations);
        if (atoms.Count != 1)
        {
            throw TypeError();
        }

        var item = atoms[0];
        if (item.Kind == XdmItemKind.QName)
        {
            _ = item.TryGetQName(out var qname);

            // A target or a prefix is a name without a namespace; a marked name such as #p is one.
            if (_kind is ComputedNodeKind.ProcessingInstruction or ComputedNodeKind.Namespace)
            {
                return !string.IsNullOrEmpty(qname!.Name.NamespaceName)
                    ? throw TypeError()
                    : new ComputedName(string.Empty, null, qname.Name.LocalName);
            }

            return new ComputedName(qname!.Name.NamespaceName ?? string.Empty, qname.Prefix, qname.Name.LocalName);
        }

        // XPath 4.0 coerces the name expression to the types of a name, which include xs:anyURI.
        if (item.Kind is not (XdmItemKind.XsString or XdmItemKind.UntypedAtomic or XdmItemKind.AnyUri))
        {
            throw TypeError();
        }

        if (_kind == ComputedNodeKind.Namespace)
        {
            // The prefix is an NCName, or the zero-length string for the default namespace; it is not trimmed.
            var prefix = AtomicText(item);
            if (prefix.Length != 0 && !XmlNames.IsNCName(prefix.AsSpan()))
            {
                throw Error("XQDY0074", $"'{prefix}' is not an NCName.");
            }

            return new ComputedName(string.Empty, null, prefix);
        }

        var text = AtomicText(item).Trim(' ', '\t', '\r', '\n');
        if (_kind == ComputedNodeKind.ProcessingInstruction)
        {
            return new ComputedName(string.Empty, null, text);
        }

        // The string form Q{uri}local of an expanded name (XPath 4.0, 4.12.3): its namespace is the URI, and no default namespace applies.
        var expanded = BracedQualifiedName.TryParse(text, true, out var uri, out var qualifier, out var local);
        if (expanded.HasValue)
        {
            return expanded.Value
                ? new ComputedName(uri, qualifier, local)
                : throw Error("XQDY0074", $"'{text}' is not a lexical QName or a URIQualifiedName.");
        }

        return ParseLexicalQName(text);
    }

    // A lexical QName resolved with the static context; the default element namespace applies to an unprefixed element name only.
    private ComputedName ParseLexicalQName(string text)
    {
        var colon = text.AsSpan().IndexOf(':');
        var prefix = colon < 0 ? null : text.Substring(0, colon);
        var local = colon < 0 ? text : text.Substring(colon + 1);
        if (!XmlNames.IsNCName(local.AsSpan()) || (prefix is not null && !XmlNames.IsNCName(prefix.AsSpan())))
        {
            throw Error("XQDY0074", $"'{text}' is not a lexical QName.");
        }

        if (prefix is null)
        {
            var space =
                _kind == ComputedNodeKind.Element
                    ? _staticContext.DefaultElementNamespace ?? string.Empty
                    : string.Empty;
            return new ComputedName(space, null, local);
        }

        if (string.Equals(prefix, "xml", StringComparison.Ordinal))
        {
            return new ComputedName(XmlNamespace, prefix, local);
        }

        if (!_staticContext.TryResolveNamespace(prefix, out var uri))
        {
            throw Error("XQDY0074", $"The prefix '{prefix}' is not declared in the static context.");
        }

        return new ComputedName(uri!, prefix, local);
    }

    // A namespace constructor cannot bind xmlns, the xml prefix to another URI, a reserved URI, or a prefix to the empty URI (XQDY0101).
    private void CheckNamespace(string prefix, string uri)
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

    private XPathException Error(string code, string message) => CreateError(code, message);

    // The codes of the node constructors are the codes of XQuery 1.0, which XPath 4.0 shares; they carry the kind of their family.
    private XPathException CreateError(string code, string message)
    {
        var kind = code[2] == 'T' ? XPathErrorKind.Type : XPathErrorKind.Dynamic;
        return new XPathException(
            new XPathDiagnostic(new XPathErrorCode(code), kind, message, _location.Offset, _location.Length)
        );
    }

    // The sink reports with its own exception; the evaluation reports an XPathException with the location of the constructor.
    private XPathException Translate(NodeConstructionException failure, XPathEvaluationContext context) =>
        failure.Code switch
        {
            NodeConstructionException.WorkBudgetExceeded => XPathLimitErrors.WorkBudget(context.WorkBudget?.Limit ?? 0),
            NodeConstructionException.NodeCountExceeded => XPathLimitErrors.SequenceSize(
                context.Limits.MaxSequenceSize,
                _location
            ),
            "XPTY0004" => TypeError(),
            _ => Error(failure.Code, failure.Message),
        };
}
