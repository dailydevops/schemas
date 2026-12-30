namespace NetEvolve.Schemas.XPath.Collations;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the collation group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds <c>fn:compare</c>, <c>fn:codepoint-equal</c>, and <c>fn:default-collation</c>.
/// </summary>
/// <remarks>
/// Limitations: the codepoint and the HTML ASCII case-insensitive collation ship; every other collation URI is FOCH0002 (#123 AP19, DEF-43 (#55))
/// unless a host registers one on the static context (<c>XPathStaticContext.Builder.WithCollation</c>); the functions that take a
/// collation argument resolve it through that registry (#752).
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

        // The registry takes the first match, so the function of XPath 4.0 comes first.
        builder.Add(CompareFunction.CreateForXPath40());
        builder.Add(new CompareFunction());
        builder.Add(new CodepointEqualFunction());
        builder.Add(new DefaultCollationFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("compare", "xs:integer?");
        builder.Declare("codepoint-equal", "xs:boolean?");
        builder.Declare("default-collation", "xs:string");
    }
}
