namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:path</c> (Functions and Operators 3.1, 14.1.5): a path expression that selects the node from the root of its tree, with
/// every element and attribute name in the form <c>Q{uri}local</c>, a position among the siblings of the same kind and name on each
/// step but the attributes, and <c>Q{http://www.w3.org/2005/xpath-functions}root()</c> at the start when the root is not a document
/// node. The empty sequence gives the empty sequence; without an argument the function describes the context item. Under XPath 4.0 the second
/// parameter takes the options of <see cref="PathOptions"/>: a path relative to an origin, lexical names, prefixes, and no positions.
/// </summary>
internal sealed class PathFunction : Delta3Function
{
    private readonly bool _withOptions;

    /// <summary>Initializes a new instance of the <see cref="PathFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    public PathFunction(bool withOptions = false)
        : base(
            "path",
            withOptions ? 2 : 0,
            withOptions ? 2 : 1,
            withOptions
                ? [OptionalNode, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]
                : [OptionalNode]
        ) => _withOptions = withOptions;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _withOptions ? XPathVersionMask.V40 : base.Versions;

    /// <inheritdoc />
    /// <exception cref="XPathException">An option is invalid (XPTY0004, FORG0001), or the option <c>origin</c> is no ancestor of the node (FOPA0001).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = _withOptions ? PathOptions.Read(invocation.Arguments[1]) : PathOptions.Default;
        if (TryGetNode(ref invocation, 0, out var node))
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromString(PathOf(node, options, invocation.Context)));
        }

        return XPathEvaluationStatus.Ok;
    }

    private static string PathOf(XPathNode node, PathOptions options, XPathEvaluationContext context)
    {
        var below = new List<XPathNode>();
        var root = node;
        if (options.HasOrigin)
        {
            // The origin is a proper ancestor: the walk ends at its child, and a node that is the origin or lies outside of it is an error.
            while (true)
            {
                var parent = root.Parent();
                if (parent.IsEmpty())
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOPA0001);
                }

                below.Add(root);
                if (parent.IsSameNode(options.Origin))
                {
                    break;
                }

                root = parent;
            }
        }
        else
        {
            for (var parent = root.Parent(); !parent.IsEmpty(); parent = root.Parent())
            {
                below.Add(root);
                root = parent;
            }

            var isDocument = root.Kind == XdmNodeKind.Document;
            if (below.Count == 0 && isDocument)
            {
                return "/";
            }

            if (!isDocument)
            {
                return Steps(
                    new StringBuilder(options.FunctionName("root")).Append("()"),
                    below,
                    options,
                    context,
                    false
                );
            }
        }

        return Steps(new StringBuilder(), below, options, context, options.HasOrigin);
    }

    private static string Steps(
        StringBuilder builder,
        List<XPathNode> below,
        PathOptions options,
        XPathEvaluationContext context,
        bool relative
    )
    {
        for (var i = below.Count - 1; i >= 0; i--)
        {
            if (!relative || i != below.Count - 1)
            {
                _ = builder.Append('/');
            }

            Step(builder, below[i], options, context);
        }

        return builder.ToString();
    }

    private static void Step(StringBuilder builder, XPathNode node, PathOptions options, XPathEvaluationContext context)
    {
        var names = node.Tree!.Names;
        var name = node.Name();
        switch (node.Kind)
        {
            case XdmNodeKind.Element:
                _ = builder.Append(
                    options.ElementName(
                        options.Lexical ? LexicalNames.Get(names, name) : string.Empty,
                        names.GetString(name.NamespaceUri),
                        names.GetString(name.Local)
                    )
                );
                Position(builder, node, options, context);
                break;
            case XdmNodeKind.Attribute:
                _ = builder.Append('@');
                _ = builder.Append(
                    options.AttributeName(
                        options.Lexical ? LexicalNames.Get(names, name) : string.Empty,
                        names.GetString(name.NamespaceUri),
                        names.GetString(name.Local)
                    )
                );
                break;
            case XdmNodeKind.Text:
                _ = builder.Append("text()");
                Position(builder, node, options, context);
                break;
            case XdmNodeKind.Comment:
                _ = builder.Append("comment()");
                Position(builder, node, options, context);
                break;
            case XdmNodeKind.ProcessingInstruction:
                _ = builder.Append("processing-instruction(").Append(names.GetString(name.Local)).Append(')');
                Position(builder, node, options, context);
                break;
            default:
                var prefix = names.GetString(name.Local);
                _ =
                    prefix.Length == 0
                        ? builder.Append("namespace::*[").Append(options.FunctionName("local-name")).Append("()=\"\"]")
                        : builder.Append("namespace::").Append(prefix);
                break;
        }
    }

    // The position among the preceding siblings of the same kind, and of the same name for an element or a processing instruction.
    private static void Position(
        StringBuilder builder,
        XPathNode node,
        PathOptions options,
        XPathEvaluationContext context
    )
    {
        if (!options.Indexes)
        {
            return;
        }

        var position = 1;
        var name = node.Name();
        for (var sibling = node.Parent().FirstChild(); !sibling.IsSameNode(in node); sibling = sibling.NextSibling())
        {
            context.Charge(1);
            if (
                sibling.Kind == node.Kind
                && (node.Kind is XdmNodeKind.Text or XdmNodeKind.Comment || SameName(sibling.Name(), name, node.Kind))
            )
            {
                position++;
            }
        }

        _ = builder.Append('[').Append(position.ToString(CultureInfo.InvariantCulture)).Append(']');
    }

    private static bool SameName(XmlName left, XmlName right, XdmNodeKind kind) =>
        left.Local == right.Local
        && (kind == XdmNodeKind.ProcessingInstruction || left.NamespaceUri == right.NamespaceUri);
}
