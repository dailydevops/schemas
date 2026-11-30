namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The default collation of a scope for any binding.</summary>
internal static class QueryCollations
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    /// <summary>Gets the default collation of a scope.</summary>
    /// <param name="binding">The binding, <see langword="null"/> for one that knows the built-in collations only.</param>
    /// <param name="scope">The scope.</param>
    /// <returns>The collation, or <see langword="null"/> when the scope has no list or none of its URIs is supported.</returns>
    internal static XPathCollation? DefaultOf(IQueryBinding? binding, QueryStaticScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return binding is ICollationBinding known
            ? known.DefaultCollationOf(scope)
            : FirstSupported(XPathStaticContext.Default, scope.DefaultCollation);
    }

    /// <summary>Takes the first URI of a list that a static context knows.</summary>
    /// <param name="statics">The static context, whose base URI resolves a relative URI.</param>
    /// <param name="list">The whitespace separated list, <see langword="null"/> for none.</param>
    /// <returns>The collation, or <see langword="null"/> when none of the URIs is known.</returns>
    internal static XPathCollation? FirstSupported(XPathStaticContext statics, string? list)
    {
        ArgumentNullException.ThrowIfNull(statics);

        if (list is null)
        {
            return null;
        }

        foreach (var uri in list.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (statics.TryGetCollation(uri, out var collation))
            {
                return collation;
            }
        }

        return null;
    }
}
