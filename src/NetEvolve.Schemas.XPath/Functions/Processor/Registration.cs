namespace NetEvolve.Schemas.XPath.Functions.Processor;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of <c>fn:message</c> and <c>fn:system-properties</c>: its module initializer stages <see cref="Register"/>
/// into the default catalog (#123, AP8, option B). Both functions are available in XPath 4.0 only.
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

        builder.Add(new MessageFunction(1));
        builder.Add(new MessageFunction(2));
        builder.Add(new SystemPropertiesFunction());

        builder.Declare("message", "empty-sequence()");
        builder.Declare("system-properties", "map(xs:QName, xs:anyAtomicType)");
    }
}
