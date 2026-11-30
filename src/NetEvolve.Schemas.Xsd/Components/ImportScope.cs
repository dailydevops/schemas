namespace NetEvolve.Schemas.Xsd.Components;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;

/// <summary>
/// The namespaces each schema document may refer to: its own, the ones it imports directly, the schema namespace, and the XML
/// namespace (<c>src-resolve</c>, Structures 1.0, 4.2.3).
/// </summary>
/// <remarks>The root documents of one schema set see each other. A document the scope knows nothing about, and a reference without a document, are not restricted.</remarks>
internal sealed class ImportScope
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private readonly Dictionary<string, HashSet<string>> _visible = new(StringComparer.Ordinal);

    private readonly Dictionary<string, HashSet<string>> _own = new(StringComparer.Ordinal);

    private readonly Dictionary<string, List<string>> _includers = new(StringComparer.Ordinal);

    private readonly HashSet<string> _everywhere = new(StringComparer.Ordinal);

    /// <summary>Allows every document to refer to a namespace: the namespace of a root document of a schema set that has several roots.</summary>
    /// <param name="namespaceName">The namespace, empty for none.</param>
    internal void AllowEverywhere(string namespaceName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);

        _ = _everywhere.Add(namespaceName);
    }

    /// <summary>Allows a document to refer to a namespace.</summary>
    /// <param name="source">The system identifier of the document, <see langword="null"/> when it has none.</param>
    /// <param name="namespaceName">The namespace, empty for none.</param>
    internal void Allow(string? source, string namespaceName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);

        if (source is null)
        {
            return;
        }

        if (!_visible.TryGetValue(source, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            _visible.Add(source, set);
        }

        _ = set.Add(namespaceName);
    }

    /// <summary>Records the effective target namespace of a document.</summary>
    /// <param name="source">The system identifier of the document, <see langword="null"/> when it has none.</param>
    /// <param name="namespaceName">The namespace, empty for none.</param>
    internal void Declare(string? source, string namespaceName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);

        Allow(source, namespaceName);
        if (source is null)
        {
            return;
        }

        if (!_own.TryGetValue(source, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            _own.Add(source, set);
        }

        _ = set.Add(namespaceName);
    }

    /// <summary>Records that a document includes, redefines, or overrides another one.</summary>
    /// <param name="includer">The system identifier of the including document.</param>
    /// <param name="included">The system identifier of the included document.</param>
    internal void Include(string? includer, string? included)
    {
        if (includer is null || included is null)
        {
            return;
        }

        if (!_includers.TryGetValue(included, out var list))
        {
            list = [];
            _includers.Add(included, list);
        }

        if (!list.Contains(includer))
        {
            list.Add(includer);
        }
    }

    /// <summary>
    /// Determines whether the document of a reference may use a component: one that an included document declares belongs
    /// to the schema of the documents that include it, directly or through their includers, so another document of the
    /// same namespace outside that tree cannot refer to it.
    /// </summary>
    /// <param name="location">The location of the reference.</param>
    /// <param name="target">The component.</param>
    /// <returns><see langword="true"/> when the component may be used.</returns>
    internal bool IsVisible(DocumentLocation location, IXsdComponent target)
    {
        ArgumentNullException.ThrowIfNull(target);

        var from = location.Source;
        var declared = target.Location.Source;
        if (
            from is null
            || declared is null
            || string.Equals(from, declared, StringComparison.Ordinal)
            || !_includers.ContainsKey(declared)
            || !_own.TryGetValue(from, out var own)
            || !own.Contains(target.Name.NamespaceName)
        )
        {
            return true;
        }

        var chain = new HashSet<string>(StringComparer.Ordinal);
        Includers(declared, chain);
        var mine = new HashSet<string>(StringComparer.Ordinal);
        Includers(from, mine);
        return chain.Overlaps(mine);
    }

    // A document and every document that includes it, directly or through other includers; a circle of includes ends at the first repeat.
    private void Includers(string source, HashSet<string> chain)
    {
        if (!chain.Add(source) || !_includers.TryGetValue(source, out var list))
        {
            return;
        }

        foreach (var includer in list)
        {
            Includers(includer, chain);
        }
    }

    /// <summary>Determines whether the document of a reference may refer to the namespace of its name.</summary>
    /// <param name="location">The location of the reference.</param>
    /// <param name="name">The referenced expanded name.</param>
    /// <returns><see langword="true"/> when the reference may be resolved.</returns>
    internal bool IsVisible(DocumentLocation location, XPathQName name)
    {
        var source = location.Source;
        var space = name.NamespaceName;
        return source is null
            || !_visible.TryGetValue(source, out var set)
            || set.Contains(space)
            || _everywhere.Contains(space)
            || string.Equals(space, SchemaGrammar.Namespace, StringComparison.Ordinal)
            || string.Equals(space, XmlNamespace, StringComparison.Ordinal);
    }
}
