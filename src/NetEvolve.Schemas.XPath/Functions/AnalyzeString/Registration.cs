namespace NetEvolve.Schemas.XPath.Functions.AnalyzeString;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Regex;

/// <summary>
/// The registration file of the <c>fn:analyze-string</c> group: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B). The function is available from XPath 3.0 on, with a registration of its own for XPath 4.0 and shares the pattern cache of the regular expression
/// functions.
/// </summary>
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

        // XPath 4.0 has its own registration, listed first, like the regular expression functions: its patterns follow the 4.0 syntax (#3417).
        builder.Add(new AnalyzeStringFunction(PatternCache.Shared, XPathVersionMask.V40));
        builder.Add(new AnalyzeStringFunction(PatternCache.Shared));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("analyze-string", "element(Q{http://www.w3.org/2005/xpath-functions}analyze-string-result)");
    }
}
