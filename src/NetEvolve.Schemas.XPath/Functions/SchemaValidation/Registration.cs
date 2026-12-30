namespace NetEvolve.Schemas.XPath.Functions.SchemaValidation;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of <c>fn:xsd-validator</c> (Functions and Operators 4.0): its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B). The function is visible in XPath 4.0 only and unknown in XPath 3.1 and below.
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

        builder.Add(new XsdValidatorFunction());

        // The function item is a function of arity one; the record type of its result carries no record label here.
        builder.Declare("xsd-validator", "function(*)");
        builder.DeclareParameter("xsd-validator", 0, "map(*)?");
    }
}
