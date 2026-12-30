namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the URI functions that Functions and Operators 4.0 adds: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B). Every function here is visible in XPath 4.0 only and unknown in XPath 3.1 and below.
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

        builder.Add(new DecodeFromUriFunction());
        builder.Add(new ParseUriFunction());
        builder.Add(new BuildUriFunction());

        // fn:parse-uri returns the fn:uri-structure-record map of Functions and Operators 4.0, which carries no record label here.
        builder.Declare("decode-from-uri", "xs:string");
        builder.Declare("parse-uri", "map(xs:string, item()*)?");
        builder.Declare("build-uri", "xs:string");
        builder.DeclareParameter("parse-uri", 1, "map(*)?");
        builder.DeclareParameter("build-uri", 0, "map(*)");
        builder.DeclareParameter("build-uri", 1, "map(*)?");
    }
}
