namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the element-to-map group (Functions and Operators 4.0, #3342, #3343): its module initializer stages
/// <see cref="Register"/> into the default catalog (#123, AP8, option B). The functions exist in XPath 4.0 only.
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

        builder.Add(new ElementToMapFunction());
        builder.Add(new ElementToMapPlanFunction());
        builder.Add(new MapToElementFunction());

        builder.Declare("element-to-map", "map(xs:string, item()?)?");
        builder.DeclareParameter("element-to-map", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("element-to-map-plan", "map(xs:string, record(*))");
        builder.Declare("map-to-element", "element()?");
        builder.DeclareParameter("map-to-element", 0, "map(*)?", XPathVersionMask.V40);
        builder.DeclareParameter("map-to-element", 1, "map(*)?", XPathVersionMask.V40);
    }
}
