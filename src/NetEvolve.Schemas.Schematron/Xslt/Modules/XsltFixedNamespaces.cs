namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The fixed namespace bindings of a stylesheet module (XSLT 4.0, the <c>fixed-namespaces</c> attribute of the outermost element). When the attribute is
/// present, its bindings are the whole set of namespace bindings of the XPath expressions, patterns, QName attributes, and types of the module; the
/// in-scope namespaces of the elements are not used for them. The table is registered per module tree when the linker reads the module and looked up
/// from any element of the tree.
/// </summary>
internal sealed class XsltFixedNamespaces
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";
    private const string Constraint = "XTSE0122";
    private const string AttributeName = "fixed-namespaces";

    private static readonly ConditionalWeakTable<object, XsltFixedNamespaces> Tables = new();

    // The prefixes of the token #standard, with the namespaces that the specifications bind them to by convention.
    private static readonly (string Prefix, string Uri)[] Conventional =
    [
        ("xsl", "http://www.w3.org/1999/XSL/Transform"),
        ("xml", XmlNamespace),
        ("xs", "http://www.w3.org/2001/XMLSchema"),
        ("xsi", "http://www.w3.org/2001/XMLSchema-instance"),
        ("fn", "http://www.w3.org/2005/xpath-functions"),
        ("math", "http://www.w3.org/2005/xpath-functions/math"),
        ("map", "http://www.w3.org/2005/xpath-functions/map"),
        ("array", "http://www.w3.org/2005/xpath-functions/array"),
        ("err", "http://www.w3.org/2005/xqt-errors"),
    ];

    private readonly Dictionary<string, string> _bindings = new(StringComparer.Ordinal);

    private XsltFixedNamespaces() => _bindings["xml"] = XmlNamespace;

    /// <summary>Gets the bindings, by prefix.</summary>
    internal IReadOnlyDictionary<string, string> Bindings => _bindings;

    /// <summary>Gets the fixed bindings of the module that an element belongs to.</summary>
    /// <param name="element">The element of a stylesheet module.</param>
    /// <returns>The bindings, or <see langword="null"/> when the root of the module has no <c>fixed-namespaces</c>.</returns>
    internal static XsltFixedNamespaces? Of(XPathNode element) =>
        element.Tree is { } tree && Tables.TryGetValue(tree, out var table) ? table : null;

    /// <summary>Looks a non-empty prefix up in the fixed bindings.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="namespaceName">The namespace name when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the prefix is bound.</returns>
    internal bool TryResolve(string prefix, out string namespaceName) =>
        _bindings.TryGetValue(prefix, out namespaceName!);

    /// <summary>Reads the <c>fixed-namespaces</c> attribute of the root of a module and registers the bindings for the tree of the module.</summary>
    /// <param name="root">The root element of the module: <c>xsl:stylesheet</c>, <c>xsl:transform</c>, or <c>xsl:package</c>.</param>
    /// <param name="systemId">The system identifier of the module.</param>
    /// <param name="loader">The loader that retrieves the document of a URI token.</param>
    /// <param name="problems">Receives the problem.</param>
    /// <param name="cancellationToken">The token that the load observes.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryRegister(
        XPathNode root,
        string? systemId,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(loader);
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentNullException.ThrowIfNull(root.Tree);
        cancellationToken.ThrowIfCancellationRequested();

        var location = XsltElementResolver.LocationOf(root, systemId);
        if (XsltStandardScope.Read(root.Node, root.Tree.Names, "_" + AttributeName) is not null)
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.XsltUnsupported,
                    "The shadow attribute '_fixed-namespaces' is not supported: write the attribute 'fixed-namespaces'.",
                    location
                )
            );
            return false;
        }

        if (!XsltElementReader.TryGetAttribute(root, AttributeName, out var value))
        {
            return true;
        }

        var table = new XsltFixedNamespaces();
        foreach (var token in value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!table.TryAdd(root, token, systemId, location, loader, problems, cancellationToken))
            {
                return false;
            }
        }

        _ = Tables.Remove(root.Tree);
        Tables.Add(root.Tree, table);
        return true;
    }

    private bool TryAdd(
        XPathNode root,
        string token,
        string? systemId,
        DocumentLocation location,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The first form that applies wins (XSLT 4.0, the fixed-namespaces attribute).
        if (string.Equals(token, "#standard", StringComparison.Ordinal))
        {
            foreach (var (prefix, uri) in Conventional)
            {
                _bindings[prefix] = uri;
            }

            return true;
        }

        if (IsNcName(token))
        {
            if (XsltElementReader.TryResolveNativePrefix(root, token, out var bound) && token.Length > 0)
            {
                return TryBind(token, bound, location, problems);
            }

            foreach (var (prefix, uri) in Conventional)
            {
                if (string.Equals(prefix, token, StringComparison.Ordinal))
                {
                    return TryBind(prefix, uri, location, problems);
                }
            }
        }

        var equals = token.IndexOfAny(['=']);
        if (equals > 0 && IsNcName(token.Substring(0, equals)))
        {
            return TryBind(token.Substring(0, equals), token.Substring(equals + 1), location, problems);
        }

        if (equals >= 0)
        {
            return Fail($"The token '{token}' of fixed-namespaces is not of the form prefix=uri.", location, problems);
        }

        return TryAddDocument(token, systemId, location, loader, problems, cancellationToken);
    }

    private bool TryAddDocument(
        string token,
        string? systemId,
        DocumentLocation location,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reference = new ModuleReference(ModuleKind.XsltInclude, token, systemId, location);
        if (!loader.TryLoad(in reference, cancellationToken, out var loaded, out var problem))
        {
            problems.Add(
                new SchematronProblem(
                    problem.Code,
                    problem.Message,
                    problem.Location,
                    Constraint,
                    problem.ErrorNamespace,
                    problem.IsUncatchable
                )
            );
            return false;
        }

        var outermost = loaded.Root.Node.FirstChild;
        while (!outermost.IsEmpty && outermost.Kind != XmlNodeKind.Element)
        {
            outermost = outermost.NextSibling;
        }

        if (outermost.IsEmpty)
        {
            return Fail($"The document '{token}' of fixed-namespaces has no root element.", location, problems);
        }

        // Only the namespace bindings of the outermost element count; the default namespace has no prefix to bind.
        var names = loaded.Root.Tree!.Names;
        for (var ns = outermost.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            if (!ns.Name.Local.IsEmpty)
            {
                var prefix = names.GetString(ns.Name.Local);
                if (!string.Equals(prefix, "xml", StringComparison.Ordinal))
                {
                    _bindings[prefix] = ns.StringValue;
                }
            }
        }

        return true;
    }

    private bool TryBind(string prefix, string uri, DocumentLocation location, IProblemSink problems)
    {
        if (
            string.Equals(prefix, "xmlns", StringComparison.Ordinal)
            || string.Equals(uri, XmlnsNamespace, StringComparison.Ordinal)
        )
        {
            return Fail("The prefix xmlns and its namespace cannot be bound by fixed-namespaces.", location, problems);
        }

        if (
            string.Equals(prefix, "xml", StringComparison.Ordinal)
            != string.Equals(uri, XmlNamespace, StringComparison.Ordinal)
        )
        {
            return Fail(
                "The prefix xml and the XML namespace can only be bound to each other by fixed-namespaces.",
                location,
                problems
            );
        }

        if (uri.Length == 0)
        {
            return Fail(
                $"The prefix '{prefix}' of fixed-namespaces needs a non-empty namespace URI.",
                location,
                problems
            );
        }

        _bindings[prefix] = uri;
        return true;
    }

    private static bool IsNcName(string text) => XmlNames.IsNCName(text.AsSpan());

    private static bool Fail(string message, DocumentLocation location, IProblemSink problems)
    {
        problems.Add(new SchematronProblem(SchematronDiagnosticCodes.ModuleInvalid, message, location, Constraint));
        return false;
    }
}
