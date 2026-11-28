namespace NetEvolve.Schemas.Schematron.Xslt.Whitespace;

using System;

/// <summary>
/// One name test of the <c>elements</c> attribute of <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> (XSLT 2.0 section 4.3): the
/// wildcard <c>*</c>, <c>prefix:*</c> or <c>Q{uri}*</c> for a namespace, <c>*:local</c> for a local name, and a QName. Its default
/// priority is the one of a name test in a pattern: 0 for a QName, -0.25 for a namespace or local name wildcard, -0.5 for <c>*</c>.
/// </summary>
internal readonly struct XsltWhitespaceTest
{
    private readonly string? _namespace;
    private readonly string? _local;

    private XsltWhitespaceTest(string? namespaceName, string? local)
    {
        _namespace = namespaceName;
        _local = local;
    }

    /// <summary>Gets the default priority of the test.</summary>
    internal double Priority =>
        _namespace is null && _local is null ? -0.5
        : _namespace is null || _local is null ? -0.25
        : 0;

    /// <summary>Creates the test <c>*</c>.</summary>
    internal static XsltWhitespaceTest Any() => new(null, null);

    /// <summary>Creates the test for every element of a namespace.</summary>
    /// <param name="namespaceName">The namespace name, empty for no namespace.</param>
    internal static XsltWhitespaceTest InNamespace(string namespaceName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);

        return new(namespaceName, null);
    }

    /// <summary>Creates the test for a local name in every namespace.</summary>
    /// <param name="local">The local name.</param>
    internal static XsltWhitespaceTest WithLocal(string local)
    {
        ArgumentNullException.ThrowIfNull(local);

        return new(null, local);
    }

    /// <summary>Creates the test for one expanded name.</summary>
    /// <param name="namespaceName">The namespace name, empty for no namespace.</param>
    /// <param name="local">The local name.</param>
    internal static XsltWhitespaceTest Named(string namespaceName, string local)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);
        ArgumentNullException.ThrowIfNull(local);

        return new(namespaceName, local);
    }

    /// <summary>Determines whether an element name matches.</summary>
    /// <param name="namespaceName">The namespace name of the element, empty for none.</param>
    /// <param name="local">The local name of the element.</param>
    /// <returns><see langword="true"/> when the test matches.</returns>
    internal bool Matches(string namespaceName, string local) =>
        (_namespace is null || string.Equals(_namespace, namespaceName, StringComparison.Ordinal))
        && (_local is null || string.Equals(_local, local, StringComparison.Ordinal));
}
