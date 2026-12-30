namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The lowering of a direct element constructor. The namespace declaration attributes come first: they bind the prefixes (and the default element
/// namespace) for the whole element, its attribute names, and the enclosed expressions inside it, so the lowering of the element continues in a
/// derived static context and restores the outer one afterwards. Then the names are resolved, and the static errors are raised.
/// </summary>
internal static class DirectConstructorLowering
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    /// <summary>Registers the lowering of <see cref="DirectElementExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<DirectElementExpression>(static (node, context) => Lower(node, context));

    private static DirectElementNode Lower(DirectElementExpression node, LoweringContext context)
    {
        var outer = context.StaticContext;
        var declarations = ReadDeclarations(node);
        var scope = declarations.Count == 0 ? outer : Derive(outer, declarations);
        var previous = context.EnterStaticContext(scope);
        try
        {
            var name = ResolveElementName(node.Name, scope);
            var attributes = LowerAttributes(node, context, scope);
            var content = LowerContent(node.Content, context, DirectConstructorSettings.GetBoundarySpace(scope));
            return new DirectElementNode(
                name,
                declarations,
                InheritedDeclarations(outer, declarations),
                attributes,
                content,
                node.Location,
                DirectConstructorSettings.GetCopyNamespaces(scope),
                scope.StaticBase.Text
            );
        }
        finally
        {
            _ = context.EnterStaticContext(previous);
        }
    }

    // The namespace declaration attributes of the element with their validation: XQST0071, XQST0070, XQST0085, XQST0046.
    private static List<DirectNamespaceDeclaration> ReadDeclarations(DirectElementExpression node)
    {
        List<DirectNamespaceDeclaration> declarations = [];
        HashSet<string> seen = [];
        foreach (var attribute in node.Attributes)
        {
            if (!attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            var location = attribute.Name.Location;
            var prefix = attribute.Name.Prefix is null ? string.Empty : attribute.Name.LocalName;
            var uri = Join(attribute.Parts);
            if (seen.Contains(prefix))
            {
                throw Error("XQST0071", "A namespace is declared twice on one element.", location);
            }

            // The prefix xml is bound to the XML namespace and to nothing else, and no other prefix is bound to it; xmlns is never declared.
            var isXmlNamespace = string.Equals(uri, XmlNamespace, StringComparison.Ordinal);
            if (
                prefix == "xmlns"
                || (prefix == "xml") != isXmlNamespace
                || string.Equals(uri, XmlnsNamespace, StringComparison.Ordinal)
            )
            {
                throw Error("XQST0070", "A namespace declaration uses a reserved prefix or namespace.", location);
            }

            if (prefix.Length > 0 && uri.Length == 0)
            {
                throw Error("XQST0085", "A prefix cannot be bound to the zero-length namespace.", location);
            }

            if (uri.Length > 0 && !Uri.TryCreate(uri, UriKind.RelativeOrAbsolute, out _))
            {
                throw Error("XQST0046", $"'{uri}' is not a valid URI.", location);
            }

            // The binding of xml is implicit: it is validated and counted for XQST0071 but neither scoped nor declared on the element.
            if (prefix != "xml")
            {
                declarations.Add(new DirectNamespaceDeclaration(prefix, uri));
            }

            _ = seen.Add(prefix);
        }

        return declarations;
    }

    // The declarations of the enclosing direct constructors that this element does not override (3.7.4): the element has them in scope when it is
    // built on its own, as the result of an enclosed expression.
    private static List<DirectNamespaceDeclaration> InheritedDeclarations(
        XPathStaticContext outer,
        List<DirectNamespaceDeclaration> own
    )
    {
        List<DirectNamespaceDeclaration> inherited = [];
        foreach (var declaration in DirectConstructorSettings.GetEnclosingDeclarations(outer))
        {
            if (!own.Exists(d => string.Equals(d.Prefix, declaration.Prefix, StringComparison.Ordinal)))
            {
                inherited.Add(declaration);
            }
        }

        return inherited;
    }

    private static XPathStaticContext Derive(XPathStaticContext outer, List<DirectNamespaceDeclaration> declarations)
    {
        var builder = outer.ToBuilder();
        var isFixed = DirectConstructorSettings.GetFixedElementNamespace(outer);
        foreach (var declaration in declarations)
        {
            if (declaration.Prefix.Length > 0)
            {
                _ = builder.WithNamespace(declaration.Prefix, declaration.Uri);
            }
            else if (!isFixed)
            {
                _ = builder.WithDefaultElementNamespace(declaration.Uri.Length == 0 ? null : declaration.Uri);
            }
        }

        var derived = builder.Build();
        DirectConstructorSettings.Inherit(outer, derived, declarations);
        return derived;
    }

    private static string Join(IReadOnlyList<DirectPart> parts)
    {
        if (parts.Count == 1)
        {
            return parts[0].Text ?? string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            _ = builder.Append(part.Text);
        }

        return builder.ToString();
    }

    private static DirectName ResolveElementName(QualifiedName name, XPathStaticContext scope)
    {
        if (name.Prefix is null)
        {
            return new DirectName(null, name.LocalName, UnprefixedElementNamespace(scope));
        }

        return new DirectName(name.Prefix, name.LocalName, ResolvePrefix(name, scope));
    }

    // The xmlns attribute of an enclosing direct constructor names the element even where it does not change the fixed default (XQuery 4.0).
    private static string UnprefixedElementNamespace(XPathStaticContext scope)
    {
        foreach (var declaration in DirectConstructorSettings.GetEnclosingDeclarations(scope))
        {
            if (declaration.Prefix.Length == 0)
            {
                return declaration.Uri;
            }
        }

        return scope.DefaultElementNamespace ?? string.Empty;
    }

    private static string ResolvePrefix(QualifiedName name, XPathStaticContext scope)
    {
        if (string.Equals(name.Prefix, "xml", StringComparison.Ordinal))
        {
            return XmlNamespace;
        }

        if (!scope.TryResolveNamespace(name.Prefix!, out var uri))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        return uri!;
    }

    private static List<DirectAttributeNode> LowerAttributes(
        DirectElementExpression node,
        LoweringContext context,
        XPathStaticContext scope
    )
    {
        List<DirectAttributeNode> attributes = [];
        foreach (var attribute in node.Attributes)
        {
            if (attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            var name = attribute.Name;
            var resolved = name.Prefix is null
                ? new DirectName(null, name.LocalName, string.Empty)
                : new DirectName(name.Prefix, name.LocalName, ResolvePrefix(name, scope));
            foreach (var other in attributes)
            {
                if (
                    string.Equals(other.Name.LocalName, resolved.LocalName, StringComparison.Ordinal)
                    && string.Equals(other.Name.NamespaceUri, resolved.NamespaceUri, StringComparison.Ordinal)
                )
                {
                    throw Error("XQST0040", "Two attributes of an element have the same expanded name.", name.Location);
                }
            }

            attributes.Add(new DirectAttributeNode(resolved, LowerParts(attribute.Parts, context, false)));
        }

        return attributes;
    }

    private static List<DirectContentPart> LowerContent(
        IReadOnlyList<DirectPart> parts,
        LoweringContext context,
        BoundarySpaceMode boundarySpace
    ) => LowerParts(parts, context, boundarySpace == BoundarySpaceMode.Strip);

    // Boundary whitespace is dropped under `strip`; attribute values pass false because they have none.
    private static List<DirectContentPart> LowerParts(
        IReadOnlyList<DirectPart> parts,
        LoweringContext context,
        bool stripBoundary
    )
    {
        List<DirectContentPart> lowered = [];
        foreach (var part in parts)
        {
            if (part.Text is not null)
            {
                if (!(stripBoundary && part.IsBoundaryCandidate))
                {
                    lowered.Add(DirectContentPart.FromText(part.Text));
                }

                continue;
            }

            var executable = context.Lower(part.Expression!);
            lowered.Add(
                part.IsEnclosed
                    ? DirectContentPart.FromEnclosed(executable)
                    : DirectContentPart.FromNested((DirectNestedNode)executable)
            );
        }

        return lowered;
    }

    private static XPathException Error(string code, string message, SourceSpan location) =>
        XQueryErrors.CreateException(code, message, location.Offset, location.Length);
}
