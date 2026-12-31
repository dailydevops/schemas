namespace NetEvolve.Schemas.XPath.Functions.Maps;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the functions of the <c>map</c> namespace: its module initializer stages <see cref="Register"/> into the
/// default catalog (#123, AP8, option B). The functions are available from XPath 3.1 on.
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

        // The changed signatures of Functions and Operators 4.0 (#50, #2776): a V40 overload that comes before the unchanged V31 one, because the
        // first match wins and XPath 4.0 sees the functions of XPath 3.1 as well.
        builder.Add(new MapForEachWithPositionFunction());
        builder.Add(new MapGetWithDefaultFunction());

        builder.Add(new MapMergeFunction(functions: true));
        builder.Add(new MapMergeFunction());
        builder.Add(new MapSizeFunction());
        builder.Add(new MapKeysFunction());
        builder.Add(new MapContainsFunction());
        builder.Add(new MapGetFunction());
        builder.Add(new MapPutFunction());
        builder.Add(new MapEntryFunction());
        builder.Add(new MapRemoveFunction());
        builder.Add(new MapForEachFunction());
        builder.Add(new MapFindFunction());

        // The functions that Functions and Operators 4.0 adds; each one is visible in XPath 4.0 only (#50, #2775).
        builder.Add(new MapItemsFunction());
        builder.Add(new MapEntriesFunction());
        builder.Add(new MapEmptyFunction());
        builder.Add(new MapFilterFunction());
        builder.Add(new MapBuildFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("contains", "xs:boolean");
        builder.Declare("entry", "map(*)");
        builder.Declare("find", "array(*)");
        builder.Declare("for-each", "item()*");
        builder.Declare("get", "item()*");
        builder.Declare("keys", "xs:anyAtomicType*");
        builder.Declare("merge", "map(*)");
        builder.Declare("put", "map(*)");
        builder.Declare("remove", "map(*)");
        builder.Declare("size", "xs:integer");
        builder.Declare("items", "item()*");
        builder.Declare("entries", "map(*)*");
        builder.Declare("empty", "xs:boolean");
        builder.Declare("filter", "map(*)");
        builder.Declare("build", "map(*)");

        // The action signature of the XPath 4.0 draft (qt4cg/qtspecs f0c99407) for the V40 overload of map:for-each; an action may declare fewer parameters (#2973).
        builder.DeclareParameter(
            "for-each",
            1,
            "function(xs:anyAtomicType, item()*, xs:integer) as item()*",
            XPathVersionMask.V40
        );
    }
}
