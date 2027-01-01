namespace NetEvolve.Schemas.XPath.Compilation;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Lowers a syntax tree into an immutable executable tree (XPath 2.0, 2.2.3, static analysis phase) and reports the
/// static errors found on the way. The syntax tree is not retained.
/// </summary>
internal static class ExpressionCompiler
{
    /// <summary>Compiles a syntax tree without throwing for static errors.</summary>
    /// <param name="syntax">The syntax tree.</param>
    /// <param name="source">The source text, kept for diagnostics.</param>
    /// <param name="context">The static context.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="compiled">The compiled expression, <see langword="null"/> on failure.</param>
    /// <param name="diagnostic">The diagnostic, <see langword="default"/> on success.</param>
    /// <param name="limits">The limits the lowering recurses under; <see langword="null"/> for <see cref="XPathLimits.Default"/>.</param>
    /// <param name="optimizations">The rewrites applied to each lowered node; none by default.</param>
    /// <param name="references">Receives the host variable slots and the functions that the tree reads; <see langword="null"/> collects nothing.</param>
    /// <returns><see langword="true"/> when the tree compiled; a tree deeper than <see cref="XPathLimits.MaxRecursionDepth"/> does not.</returns>
    public static bool TryCompile(
        Expression syntax,
        string source,
        XPathStaticContext context,
        LoweringRegistry registry,
        out CompiledExpression? compiled,
        out XPathDiagnostic diagnostic,
        XPathLimits? limits = null,
        XPathOptimizations optimizations = XPathOptimizations.None,
        ICollection<object>? references = null
    )
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registry);

        try
        {
            // The declarations before the expression (XPath 4.0) apply to a copy of the static context of the caller, which stays as it is.
            var location = syntax.Location;
            if (syntax is NamespaceDeclarationsExpression declarations)
            {
                context = ApplyNamespaceDeclarations(declarations, context);
                syntax = declarations.Body;
            }

            // The typing pass is opt-in (design #2334): with the option off nothing is allocated and no pass runs.
            // A static error of the lowering (an unknown function, for example) is reported before a static type error.
            XPathException? typing = null;
            if (context.StaticTyping)
            {
                try
                {
                    _ = new StaticTypeInferrer(StaticTypeEnvironment.Create(context), limits).Infer(syntax);
                }
                catch (XPathException exception)
                {
                    typing = exception;
                }
            }

            var lowering = LoweringContext.Rent(context, registry, limits, optimizations);
            lowering.References = references;
            try
            {
                var root = lowering.Lower(syntax);
                if (typing is not null)
                {
                    throw typing;
                }

                compiled = new CompiledExpression(source, context.Version, root, lowering.MaxDepth, location);
            }
            finally
            {
                LoweringContext.Return(lowering);
            }

            diagnostic = default;
            return true;
        }
        catch (XPathException exception)
        {
            compiled = null;
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";
    private const string AnyNamespace = "##any";

    // A declaration replaces the binding of the static context; an empty namespace removes the binding (XQuery 4.0, 4.14).
    // A prefix declared twice is XQST0033; xml and xmlns as prefixes, and their namespaces on any prefix or as the default
    // element namespace, are XQST0070.
    private static XPathStaticContext ApplyNamespaceDeclarations(
        NamespaceDeclarationsExpression declarations,
        XPathStaticContext context
    )
    {
        var builder = context.ToBuilder();
        if (declarations.DefaultElementNamespace is { } defaultNamespace)
        {
            if (defaultNamespace is XmlNamespace or XmlnsNamespace)
            {
                throw XPathErrors.Exception(
                    XPathErrorCodes.XQST0070,
                    declarations.Location.Offset,
                    declarations.Location.Length
                );
            }

            // XPath 4.0: the literal ##any makes an unprefixed element name match in every namespace; any other text is a namespace name.
            _ = string.Equals(defaultNamespace, AnyNamespace, StringComparison.Ordinal)
                ? builder.WithAnyElementNamespace()
                : builder.WithDefaultElementNamespace(defaultNamespace.Length == 0 ? null : defaultNamespace);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var declaration in declarations.Declarations)
        {
            var location = declaration.Location;
            if (declaration.Prefix is "xml" or "xmlns" || declaration.NamespaceName is XmlNamespace or XmlnsNamespace)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XQST0070, location.Offset, location.Length);
            }

            if (!seen.Add(declaration.Prefix))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XQST0033, location.Offset, location.Length);
            }

            if (declaration.NamespaceName.Length == 0)
            {
                _ = builder.Namespaces.Remove(declaration.Prefix);
            }
            else
            {
                _ = builder.WithNamespace(declaration.Prefix, declaration.NamespaceName);
            }
        }

        return builder.Build();
    }
}
