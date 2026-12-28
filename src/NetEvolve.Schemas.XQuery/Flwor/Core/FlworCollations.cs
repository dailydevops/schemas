namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>Resolves the collation of a clause that compares keys (<c>order by</c>, <c>group by</c>).</summary>
internal static class FlworCollations
{
    // XQST0076: the collation is not supported.
    private const string UnsupportedCollationCode = "XQST0076";

    /// <summary>Resolves a collation URI against the static context.</summary>
    /// <param name="context">The lowering context.</param>
    /// <param name="uri">The collation URI as written, or <see langword="null"/> for the default collation of the static context.</param>
    /// <param name="location">The location reported with XQST0076.</param>
    /// <returns>The collation.</returns>
    public static XPathCollation Resolve(LoweringContext context, string? uri, SourceSpan location)
    {
        var staticContext = context.StaticContext;
        if (uri is null)
        {
            return staticContext.DefaultCollation;
        }

        return staticContext.Collations.TryResolve(uri, staticContext.StaticBase, out var collation)
            ? collation!
            : throw XQueryErrors.CreateException(
                UnsupportedCollationCode,
                "The collation of a clause is not supported.",
                location.Offset,
                location.Length
            );
    }
}
