namespace NetEvolve.Schemas.Schematron.Xslt.Documents;

using System;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// Resolves a reference against a base URI (RFC 3986, 5.2) and finds the functions of the XPath package that the document functions of
/// this folder delegate to. The catalog functions are reached through the registry, so every load goes through the pool and the resolver
/// of the evaluation context and the pool is the one <c>fn:doc</c> uses.
/// </summary>
/// <remarks>
/// Limitation: a reference that holds a fragment identifier or a character that no URI may contain is passed on as written, so the
/// catalog function rejects it as it does for <c>fn:doc</c>; the escaping of the core would otherwise hide the character.
/// </remarks>
internal static class SchemaBase
{
    private static readonly XPathStaticContext Statics = ForVersion(XPathVersion.V20);

    private static readonly XPathStaticContext Statics40 = ForVersion(XPathVersion.V40);

    private static XPathStaticContext ForVersion(XPathVersion version) =>
        XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();

    /// <summary>Resolves a reference.</summary>
    /// <param name="reference">The reference as written.</param>
    /// <param name="baseUri">The base URI, <see langword="null"/> for none.</param>
    /// <returns>The absolute URI; the reference unchanged when it cannot be resolved, so that the catalog function reports it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reference"/> is <see langword="null"/>.</exception>
    internal static string Resolve(string reference, string? baseUri)
    {
        ArgumentNullException.ThrowIfNull(reference);

        return HasForbiddenCharacter(reference) ? reference : UriReference.Resolve(reference, baseUri).Uri ?? reference;
    }

    /// <summary>Finds a function of the default catalog.</summary>
    /// <param name="localName">The local name in the function namespace.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns>The function.</returns>
    /// <exception cref="InvalidOperationException">The catalog holds no such function.</exception>
    /// <param name="version">The language version of the lookup; the two-argument <c>doc</c> exists for <see cref="XPathVersion.V40"/> only.</param>
    internal static XPathFunction Catalog(string localName, int arity, XPathVersion version = XPathVersion.V20)
    {
        var statics = version == XPathVersion.V40 ? Statics40 : Statics;
        return FunctionCatalog.Default.Registry.TryResolve(
            statics,
            new XPathQName(statics.DefaultFunctionNamespace, localName),
            arity,
            XPathHostRequirements.Xslt20Host,
            out var function
        )
            ? function!
            : throw new InvalidOperationException($"The catalog holds no function {localName}#{arity}.");
    }

    private static bool HasForbiddenCharacter(string text)
    {
        foreach (var c in text)
        {
            if (c is '#' or '"' or '<' or '>' or '\\' or '^' or '`' or '{' or '|' or '}' or <= ' ' or '\u007F')
            {
                return true;
            }
        }

        return false;
    }
}
