namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;

/// <summary>
/// The immutable compile-time scope of an expression: namespaces, declared variables, base URI, and edition. The variable slot is
/// the index in <see cref="VariableNames"/>; an empty entry is a slot that is not visible at this position, and for a name
/// that occurs more than once the last entry wins, so an inner declaration shadows an outer one.
/// </summary>
internal sealed class QueryStaticScope
{
    internal QueryStaticScope(
        IReadOnlyList<SchematronNamespace> namespaces,
        IReadOnlyList<string> variableNames,
        string? baseUri,
        SchematronEdition edition,
        string? declaredType = null,
        string? defaultElementNamespace = null,
        string? defaultCollation = null
    )
    {
        Namespaces = namespaces;
        VariableNames = variableNames;
        BaseUri = baseUri;
        Edition = edition;
        DeclaredType = declaredType;
        DefaultElementNamespace = defaultElementNamespace;
        DefaultCollation = defaultCollation;
    }

    internal IReadOnlyList<SchematronNamespace> Namespaces { get; }

    internal IReadOnlyList<string> VariableNames { get; }

    internal string? BaseUri { get; }

    internal SchematronEdition Edition { get; }

    /// <summary>Gets this scope with another base URI, or this scope when <paramref name="baseUri"/> is <see langword="null"/>.</summary>
    /// <param name="baseUri">The base URI, <see langword="null"/> to keep the current one.</param>
    /// <returns>The scope.</returns>
    internal QueryStaticScope WithBase(string? baseUri) =>
        baseUri is null
            ? this
            : new(Namespaces, VariableNames, baseUri, Edition, DeclaredType, DefaultElementNamespace, DefaultCollation);

    /// <summary>Gets this scope with the namespace declarations of an included fragment, or this scope when there are none.</summary>
    /// <param name="namespaces">The declarations, <see langword="null"/> to keep the current ones.</param>
    /// <returns>The scope.</returns>
    internal QueryStaticScope WithNamespaces(IReadOnlyList<SchematronNamespace>? namespaces) =>
        namespaces is null || ReferenceEquals(namespaces, Namespaces)
            ? this
            : new(namespaces, VariableNames, BaseUri, Edition, DeclaredType, DefaultElementNamespace, DefaultCollation);

    /// <summary>
    /// Gets the namespace of an unprefixed element name or type name in an expression (the in-scope <c>xpath-default-namespace</c>,
    /// XSLT 2.0 section 5.2), or <see langword="null"/> for no namespace.
    /// </summary>
    internal string? DefaultElementNamespace { get; }

    /// <summary>Gets this scope with another default element namespace.</summary>
    /// <param name="namespaceName">The namespace, <see langword="null"/> or empty for no namespace.</param>
    /// <returns>The scope.</returns>
    internal QueryStaticScope WithDefaultElementNamespace(string? namespaceName)
    {
        var value = string.IsNullOrEmpty(namespaceName) ? null : namespaceName;
        return string.Equals(value, DefaultElementNamespace, StringComparison.Ordinal)
            ? this
            : new(Namespaces, VariableNames, BaseUri, Edition, DeclaredType, value, DefaultCollation);
    }

    /// <summary>
    /// Gets the in-scope <c>default-collation</c> (XSLT 2.0 section 3.6.1): the whitespace separated list of collation URIs, trimmed, or
    /// <see langword="null"/> for none. The binding takes the first URI it supports (<see cref="ICollationBinding"/>).
    /// </summary>
    internal string? DefaultCollation { get; }

    /// <summary>Gets this scope with another default collation list.</summary>
    /// <param name="list">The list of collation URIs, <see langword="null"/> or blank for none.</param>
    /// <returns>The scope.</returns>
    internal QueryStaticScope WithDefaultCollation(string? list)
    {
        var value = string.IsNullOrWhiteSpace(list) ? null : list!.Trim();
        return string.Equals(value, DefaultCollation, StringComparison.Ordinal)
            ? this
            : new(Namespaces, VariableNames, BaseUri, Edition, DeclaredType, DefaultElementNamespace, value);
    }

    /// <summary>
    /// Gets the <see langword="as"/> type of the variable the expression is the value of, or <see langword="null"/>; the binding checks the
    /// value against it. The name is canonical: <c>xs:</c> plus the local name, whatever prefix the schema used.
    /// </summary>
    internal string? DeclaredType { get; }
}
