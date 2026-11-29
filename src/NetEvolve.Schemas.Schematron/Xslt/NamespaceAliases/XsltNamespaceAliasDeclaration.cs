namespace NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:namespace-alias</c> declaration: the namespace of the stylesheet that literal result elements use,
/// and the namespace and prefix that the result gets instead. It does nothing when executed, because a declaration produces no output;
/// the literal result element reads the <see cref="XsltNamespaceAliasTable"/>.
/// </summary>
internal sealed class XsltNamespaceAliasDeclaration : XsltExecutable
{
    internal XsltNamespaceAliasDeclaration(string stylesheetUri, string resultPrefix, string resultUri)
    {
        ArgumentNullException.ThrowIfNull(stylesheetUri);
        ArgumentNullException.ThrowIfNull(resultPrefix);
        ArgumentNullException.ThrowIfNull(resultUri);

        StylesheetUri = stylesheetUri;
        ResultPrefix = resultPrefix;
        ResultUri = resultUri;
    }

    /// <summary>Gets the namespace that <c>stylesheet-prefix</c> designates.</summary>
    internal string StylesheetUri { get; }

    /// <summary>Gets the prefix of <c>result-prefix</c>; empty for <c>#default</c>.</summary>
    internal string ResultPrefix { get; }

    /// <summary>Gets the namespace that <c>result-prefix</c> designates.</summary>
    internal string ResultUri { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
