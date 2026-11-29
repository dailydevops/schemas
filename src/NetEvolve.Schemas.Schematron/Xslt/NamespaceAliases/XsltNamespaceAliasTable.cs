namespace NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The namespace aliases of a stylesheet by the namespace of the stylesheet (XSLT 2.0 section 11.1.4): of several declarations for one
/// namespace the one of the highest import precedence is in effect. Two at one precedence are the error XTSE0810, which the module
/// compiler reports; here the later one in document order wins.
/// </summary>
internal sealed class XsltNamespaceAliasTable : IXsltNamespaceAliases
{
    private readonly Dictionary<string, XsltNamespaceAliasDeclaration> _byUri = new(StringComparer.Ordinal);

    /// <summary>Creates the table.</summary>
    /// <param name="declarations">The declarations with their import precedence, in document order.</param>
    internal XsltNamespaceAliasTable(
        IEnumerable<(XsltNamespaceAliasDeclaration Declaration, int Precedence)> declarations
    )
    {
        ArgumentNullException.ThrowIfNull(declarations);

        var precedences = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (declaration, precedence) in declarations)
        {
            if (!precedences.TryGetValue(declaration.StylesheetUri, out var existing) || precedence >= existing)
            {
                precedences[declaration.StylesheetUri] = precedence;
                _byUri[declaration.StylesheetUri] = declaration;
            }
        }
    }

    /// <summary>Gets the table without an alias.</summary>
    internal static XsltNamespaceAliasTable Empty { get; } = new([]);

    /// <summary>Gets the alias of a namespace.</summary>
    /// <param name="uri">The namespace of a name in the stylesheet.</param>
    /// <param name="alias">The declaration in effect when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the namespace is aliased.</returns>
    internal bool TryGet(string uri, out XsltNamespaceAliasDeclaration alias)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (uri.Length > 0 && _byUri.TryGetValue(uri, out var found))
        {
            alias = found;
            return true;
        }

        alias = null!;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetResult(string uri, out string resultPrefix, out string resultUri)
    {
        if (TryGet(uri, out var alias))
        {
            resultPrefix = alias.ResultPrefix;
            resultUri = alias.ResultUri;
            return true;
        }

        resultPrefix = resultUri = string.Empty;
        return false;
    }
}
