namespace NetEvolve.Schemas.XPath.Functions.Update;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of <c>fn:update</c>: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B). The function is available in XPath 4.0 only.
/// </summary>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the function.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new UpdateFunction());

        // The draft declares (node() | map(*) | array(*)) for the value and the result, and a JNode is a node there: the body checks it.
        builder.Declare("update", "item()");
        builder.DeclareParameter("update", 0, "item()");
        builder.DeclareParameter("update", 1, "function(*)");
        builder.DeclareParameter("update", 2, "map(*)");
    }
}
