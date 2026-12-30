namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A name test of a catch clause (XQuery 3.0, section 3.15): <c>*</c>, <c>p:*</c>, <c>*:n</c>, <c>p:n</c>, <c>n</c>, <c>Q{u}n</c>, or <c>Q{u}*</c>.</summary>
/// <param name="location">The offset and length of the test in the query text.</param>
/// <param name="prefix">The prefix of a <c>p:n</c> or <c>p:*</c> test, otherwise <see langword="null"/>.</param>
/// <param name="namespaceUri">The namespace of a <c>Q{u}n</c> or <c>Q{u}*</c> test, otherwise <see langword="null"/>.</param>
/// <param name="localName">The local name; <see langword="null"/> for a wildcard local part.</param>
/// <param name="anyNamespace"><see langword="true"/> for <c>*</c> and <c>*:n</c>, which match every namespace.</param>
internal sealed class CatchNameTest(
    SourceSpan location,
    string? prefix,
    string? namespaceUri,
    string? localName,
    bool anyNamespace
)
{
    /// <summary>Gets the offset and length of the test in the query text.</summary>
    public SourceSpan Location { get; } = location;

    /// <summary>Gets the prefix, or <see langword="null"/>.</summary>
    public string? Prefix { get; } = prefix;

    /// <summary>Gets the namespace of a braced test, or <see langword="null"/>.</summary>
    public string? NamespaceUri { get; } = namespaceUri;

    /// <summary>Gets the local name, or <see langword="null"/> for a wildcard.</summary>
    public string? LocalName { get; } = localName;

    /// <summary>Gets a value indicating whether the test matches every namespace.</summary>
    public bool AnyNamespace { get; } = anyNamespace;

    /// <summary>Resolves the test against the namespaces in scope.</summary>
    /// <param name="context">The static context that declares the prefixes.</param>
    /// <returns>The resolved test.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081).</exception>
    public ResolvedCatchTest Resolve(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (AnyNamespace)
        {
            return new ResolvedCatchTest(null, LocalName);
        }

        if (Prefix is not null)
        {
            if (!context.TryResolveNamespace(Prefix, out var uri))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPST0081, Location.Offset, Location.Length);
            }

            return new ResolvedCatchTest(uri ?? string.Empty, LocalName);
        }

        // An unprefixed name and Q{}n are in no namespace.
        return new ResolvedCatchTest(NamespaceUri ?? string.Empty, LocalName);
    }

    /// <summary>A name test with its prefix expanded.</summary>
    /// <param name="namespaceUri">The namespace, <see langword="null"/> for every namespace.</param>
    /// <param name="localName">The local name, <see langword="null"/> for every local name.</param>
    internal readonly struct ResolvedCatchTest(string? namespaceUri, string? localName)
    {
        /// <summary>Determines whether the test matches an error code.</summary>
        /// <param name="code">The error code.</param>
        /// <returns><see langword="true"/> when the code matches.</returns>
        public bool Matches(XPathErrorCode code) =>
            (namespaceUri is null || string.Equals(namespaceUri, code.Namespace, StringComparison.Ordinal))
            && (localName is null || string.Equals(localName, code.LocalName, StringComparison.Ordinal));
    }
}
