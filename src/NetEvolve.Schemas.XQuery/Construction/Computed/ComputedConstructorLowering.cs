namespace NetEvolve.Schemas.XQuery.Construction.Computed;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The lowering of the computed constructors. A literal name is resolved here, against the static context: an unprefixed element name takes the
/// default element namespace, an unprefixed attribute name has no namespace, and a prefix that the static context does not declare is the error XPST0081.
/// A processing instruction target is an NCName and needs no resolution.
/// </summary>
internal static class ComputedConstructorLowering
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Registers the lowering of <see cref="ComputedConstructorExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<ComputedConstructorExpression>(static (node, context) => Lower(node, context));

    private static ComputedConstructorNode Lower(ComputedConstructorExpression node, LoweringContext context)
    {
        var staticContext = context.StaticContext;
        ComputedName? literal = null;
        if (node.LiteralName is { } name)
        {
            literal = Resolve(node, name, staticContext);
        }

        var nameNode = node.NameExpression is { } nameExpression ? context.Lower(nameExpression) : null;
        var content = node.Content is { } contentExpression ? context.Lower(contentExpression) : null;
        return new ComputedConstructorNode(node.Kind, literal, nameNode, content, staticContext, node.Location);
    }

    private static ComputedName Resolve(
        ComputedConstructorExpression node,
        NetEvolve.Schemas.XPath.Syntax.Tree.QualifiedName name,
        XPathStaticContext staticContext
    )
    {
        if (node.Kind == ComputedConstructorKind.ProcessingInstruction)
        {
            return new ComputedName(string.Empty, null, name.LocalName);
        }

        if (name.NamespaceUri is not null)
        {
            return new ComputedName(name.NamespaceUri, null, name.LocalName);
        }

        if (name.Prefix is null)
        {
            var space =
                node.Kind == ComputedConstructorKind.Element
                    ? staticContext.DefaultElementNamespace ?? string.Empty
                    : string.Empty;
            return new ComputedName(space, null, name.LocalName);
        }

        if (string.Equals(name.Prefix, "xml", System.StringComparison.Ordinal))
        {
            return new ComputedName(XmlNamespace, name.Prefix, name.LocalName);
        }

        if (!staticContext.TryResolveNamespace(name.Prefix, out var uri))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        return new ComputedName(uri!, name.Prefix, name.LocalName);
    }
}
