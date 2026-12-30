namespace NetEvolve.Schemas.XPath.Functions.Csv;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the CSV group (Functions and Operators 4.0): <c>fn:parse-csv</c>, <c>fn:csv-to-xml</c>, and
/// <c>fn:csv-doc</c>, all of them for XPath 4.0 only.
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

        builder.Add(new ParseCsvFunction());
        builder.Add(new CsvToXmlFunction());
        builder.Add(new CsvDocFunction());

        // The result of parse-csv and csv-doc is the parsed-csv-structure-record, which built-in functions do not label yet.
        builder.Declare("parse-csv", "map(*)?");
        builder.Declare("csv-doc", "map(*)?");
        builder.Declare("csv-to-xml", "document-node()?");
    }
}
