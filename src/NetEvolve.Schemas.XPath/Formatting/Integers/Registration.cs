namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the integer formatting group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds <c>format-integer</c>, available from XPath 3.0 on.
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

        // XPath 4.0 sees the 3.1 functions too: the V40 overload comes first.
        builder.Add(new FormatIntegerFunction(xpath4: true));
        builder.Add(new FormatIntegerFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("format-integer", "xs:string");
    }
}
