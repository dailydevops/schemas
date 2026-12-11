namespace NetEvolve.Schemas.Schematron.Xslt.Globals;

using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The compiled form of a top-level <c>xsl:variable</c> or <c>xsl:param</c>: it carries the declaration for the table that the link
/// step builds and for the planner that gives it a slot, and it does nothing when executed, because a declaration produces no output
/// and a global is bound lazily, when it is first used.
/// </summary>
internal sealed class XsltGlobalDeclaration : XsltExecutable
{
    internal XsltGlobalDeclaration(XPathQName name, GlobalDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        Name = name;
        Declaration = declaration;
    }

    /// <summary>Gets the expanded name; an unprefixed name has no namespace.</summary>
    internal XPathQName Name { get; }

    /// <summary>Gets the declaration the planner takes.</summary>
    internal GlobalDeclaration Declaration { get; }

    /// <summary>
    /// Gives a global that a used package declares its key in the plan, which no other owner shares, and the views of its owner (#2344): the
    /// schema level reads it only under the name that it accepted it with.
    /// </summary>
    /// <param name="owner">The owner that declared the global.</param>
    /// <param name="packages">What each owner sees of the used packages.</param>
    /// <returns>The declaration of the owner.</returns>
    internal XsltGlobalDeclaration ForOwner(string owner, XsltPackageViews? packages)
    {
        var key = XsltPackageViews.GlobalKey(owner, Name);
        var visible =
            packages?.GlobalNamesOf(string.Empty) is { } principal && principal.TryGetValue(key, out var written)
                ? written
                : string.Empty;
        return new XsltGlobalDeclaration(
            VariableKey.ToQName(key),
            new GlobalDeclaration(
                key,
                Declaration.Value,
                Declaration.DeclaredType,
                Declaration.IsParameter,
                Declaration.IsRequired,
                Declaration.Location,
                Declaration.ContentSource,
                Declaration.BaseUri,
                visible,
                packages?.GlobalNamesOf(owner),
                Declaration.ParameterName
            )
        );
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
