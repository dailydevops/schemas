namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Construction.Core;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The evaluation of a direct element constructor (XQuery 1.0, section 3.7.1). It builds a new element on the construction sink: the namespace
/// declarations, then the attributes, then the content. A nested direct element is emitted into the same tree; an enclosed expression is evaluated
/// and its items go to the sink, which copies nodes and joins adjacent atomic values by one space. Every evaluation creates a node with a new identity,
/// so the optimizer cannot fold it.
/// </summary>
internal sealed class DirectElementNode : DirectNestedNode
{
    private readonly DirectName _name;
    private readonly IReadOnlyList<DirectNamespaceDeclaration> _declarations;
    private readonly IReadOnlyList<DirectNamespaceDeclaration> _inherited;
    private readonly IReadOnlyList<DirectAttributeNode> _attributes;
    private readonly IReadOnlyList<DirectContentPart> _content;
    private readonly SourceSpan _location;
    private readonly XQueryConstructionOptions _options;
    private readonly string? _baseUri;

    /// <summary>Initializes a new instance of the <see cref="DirectElementNode"/> class.</summary>
    /// <param name="name">The resolved element name.</param>
    /// <param name="declarations">The namespace declarations.</param>
    /// <param name="inherited">The declarations of the enclosing constructors that the element has in scope when it is built on its own.</param>
    /// <param name="attributes">The attributes.</param>
    /// <param name="content">The content, boundary whitespace already dropped.</param>
    /// <param name="location">The location reported for an error.</param>
    /// <param name="options">The <c>copy-namespaces</c> modes of the prolog.</param>
    /// <param name="baseUri">The static base URI that the constructed tree takes, or <see langword="null"/> for none.</param>
    public DirectElementNode(
        DirectName name,
        IReadOnlyList<DirectNamespaceDeclaration> declarations,
        IReadOnlyList<DirectNamespaceDeclaration> inherited,
        IReadOnlyList<DirectAttributeNode> attributes,
        IReadOnlyList<DirectContentPart> content,
        SourceSpan location,
        XQueryConstructionOptions options,
        string? baseUri = null
    )
    {
        _options = options;
        _baseUri = baseUri;
        _name = name;
        _declarations = declarations;
        _inherited = inherited;
        _attributes = attributes;
        _content = content;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var names = new SpanInterningNameTable(100_000);
        try
        {
            using var sink = new XQueryConstructionSink(
                names,
                _options,
                context.WorkBudget,
                context.Limits.MaxSequenceSize,
                _baseUri
            );
            Emit(sink, context);
            return XdmSequence.Create(XdmItem.FromNode(new XPathNode(sink.Complete())));
        }
        catch (XQueryConstructionException failure)
        {
            throw Translate(failure, context);
        }
    }

    // Writes this element, and the elements nested in it, to the sink.
    internal override void Emit(XQueryConstructionSink sink, XPathEvaluationContext context)
    {
        // The in-scope namespaces of a direct element are the declarations of the enclosing constructors, its own declarations, and the namespaces that its
        // name and attribute names need (3.7.1.3); the prefixes that only the name or attributes of the parent use are not in scope for a nested element.
        sink.StartIsolatedElement(ToXmlName(sink, _name));
        foreach (var declaration in _inherited)
        {
            sink.NamespaceDeclaration(declaration.Prefix, declaration.Uri);
        }

        foreach (var declaration in _declarations)
        {
            sink.NamespaceDeclaration(declaration.Prefix, declaration.Uri);
        }

        foreach (var attribute in _attributes)
        {
            sink.Attribute(ToXmlName(sink, attribute.Name), AttributeValue(attribute, context));
        }

        foreach (var part in _content)
        {
            if (part.Text is not null)
            {
                sink.Text(part.Text);
            }
            else if (part.Nested is not null)
            {
                part.Nested.Emit(sink, context);
            }
            else
            {
                var items = part.Enclosed!.Evaluate(context);
                for (var i = 0; i < items.Count; i++)
                {
                    sink.Item(items[i]);
                }

                // Each enclosed expression makes its own text node: atomic values are joined within it, not across two of them.
                sink.Text(string.Empty);
            }
        }

        sink.EndElement();
    }

    private static XmlName ToXmlName(XQueryConstructionSink sink, DirectName name) =>
        sink.Names.Intern((name.Prefix ?? string.Empty).AsSpan(), name.LocalName.AsSpan(), name.NamespaceUri.AsSpan());

    // Literal text as it is; each enclosed expression atomized, the values as strings joined by one space (3.7.1.1).
    private string AttributeValue(DirectAttributeNode attribute, XPathEvaluationContext context)
    {
        var builder = new StringBuilder();
        foreach (var part in attribute.Parts)
        {
            if (part.Text is not null)
            {
                _ = builder.Append(part.Text);
                continue;
            }

            var value = part.Enclosed!.Evaluate(context);
            if (value.IsEmpty)
            {
                continue;
            }

            var atoms = XPathAtomization.Atomize(value, context.Annotations);
            for (var i = 0; i < atoms.Count; i++)
            {
                if (i > 0)
                {
                    _ = builder.Append(' ');
                }

                _ = builder.Append(AtomicText(atoms[i]));
            }
        }

        return attribute.IsXmlId ? NormalizeId(builder.ToString()) : builder.ToString();
    }

    // The value of xml:id: leading and trailing whitespace dropped, each run of whitespace inside one space.
    private static string NormalizeId(string value)
    {
        var builder = new StringBuilder(value.Length);
        var pending = false;
        foreach (var c in value)
        {
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                pending = builder.Length > 0;
                continue;
            }

            if (pending)
            {
                _ = builder.Append(' ');
                pending = false;
            }

            _ = builder.Append(c);
        }

        return builder.ToString();
    }

    // The string value of an atomic value; the casting table converts the types that are neither string nor untyped.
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
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
        }

        return text!;
    }

    // The sink reports with its own exception; the evaluation reports an XPathException with the location of the constructor.
    private XPathException Translate(XQueryConstructionException failure, XPathEvaluationContext context) =>
        failure.Code switch
        {
            XQueryConstructionException.WorkBudgetExceeded => XPathLimitErrors.WorkBudget(
                context.WorkBudget?.Limit ?? 0
            ),
            XQueryConstructionException.NodeCountExceeded => XPathLimitErrors.SequenceSize(
                context.Limits.MaxSequenceSize,
                _location
            ),
            "XPTY0004" => XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length),
            _ => XQueryErrors.CreateException(failure.Code, failure.Message, _location.Offset, _location.Length),
        };
}
