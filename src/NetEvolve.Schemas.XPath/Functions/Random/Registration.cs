namespace NetEvolve.Schemas.XPath.Functions.Random;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of <c>fn:random-number-generator</c>: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B). The function is available from XPath 3.1 on.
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

        builder.Add(new RandomNumberGeneratorFunction(withSeed: false, version40: true));
        builder.Add(new RandomNumberGeneratorFunction(withSeed: true, version40: true));
        builder.Add(new RandomNumberGeneratorFunction(withSeed: false));
        builder.Add(new RandomNumberGeneratorFunction(withSeed: true));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("random-number-generator", "map(xs:string, item())");
    }
}
