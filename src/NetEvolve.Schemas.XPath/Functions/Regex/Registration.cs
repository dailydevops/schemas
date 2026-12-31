namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the regular expression group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds <c>fn:matches</c>, <c>fn:replace</c>, and
/// <c>fn:tokenize</c> of Functions and Operators 1.0, section 7.6, over one cache of compiled patterns.
/// </summary>
/// <remarks>
/// Limitations: only the arities of XPath 2.0 are registered, so <c>fn:tokenize</c> has no one-argument form (XP-71, #334);
/// <c>xsl:analyze-string</c> is SCH-69. <c>fn:analyze-string</c> is implemented (XP-64, #332; XPath 3.0 gated).
/// </remarks>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The flag q exists from Functions and Operators 3.0 on, so XPath 2.0 has its own registration that rejects it (#404).
        var cache = PatternCache.Shared;

        // XPath 4.0 has its own registration, listed first: it allows a pattern that matches the zero-length string, the empty sequence for the
        // optional arguments, and a function item as the replacement of fn:replace (#3354).
        builder.Add(new MatchesFunction(cache, XPathVersionMask.V40));
        builder.Add(new ReplaceFunction(cache, XPathVersionMask.V40));
        builder.Add(new TokenizeFunction(cache, XPathVersionMask.V40));
        builder.Add(new MatchesFunction(cache, XPathVersionMask.V20));
        builder.Add(new ReplaceFunction(cache, XPathVersionMask.V20));
        builder.Add(new TokenizeFunction(cache, XPathVersionMask.V20));
        builder.Add(new MatchesFunction(cache, XPathVersionMask.V30 | XPathVersionMask.V31));
        builder.Add(new ReplaceFunction(cache, XPathVersionMask.V30 | XPathVersionMask.V31));
        builder.Add(new TokenizeFunction(cache, XPathVersionMask.V30 | XPathVersionMask.V31));

        // fn:regex returns the fn:compiled-regex-record map of Functions and Operators 4.0.
        builder.Add(new RegexRecordFunction(cache));

        // fn:matching-segments returns the matches of a pattern as fn:matching-segment-record items (XPath 4.0).
        builder.Add(new MatchingSegmentsFunction(cache));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("matches", "xs:boolean");
        builder.Declare("replace", "xs:string");
        builder.Declare("tokenize", "xs:string*");
        builder.Declare("regex", "map(xs:string, item())");
        builder.Declare("matching-segments", "map(xs:string, item()*)*");
    }
}
