namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the type annotation group: <c>fn:type-of</c>, <c>fn:atomic-type-annotation</c>,
/// <c>fn:node-type-annotation</c>, and <c>fn:schema-type</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407).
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

        builder.Add(new TypeOfFunction());
        builder.Add(new AtomicTypeAnnotationFunction());
        builder.Add(new NodeTypeAnnotationFunction());
        builder.Add(new SchemaTypeFunction());
    }
}
