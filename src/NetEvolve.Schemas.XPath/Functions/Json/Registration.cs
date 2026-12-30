namespace NetEvolve.Schemas.XPath.Functions.Json;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the JSON group: its module initializer stages <see cref="Register"/> into the default catalog (#123, AP8,
/// option B). The group holds <c>fn:parse-json</c>, <c>fn:json-doc</c>, <c>fn:json-to-xml</c>, and <c>fn:xml-to-json</c>, both for XPath 3.1 only.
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

        // The XPath 4.0 forms come first: a 4.0 static context also matches the version mask of 3.1, and the first match wins.
        builder.Add(new ParseJsonFunction(withOptions: false, v40: true));
        builder.Add(new ParseJsonFunction(withOptions: true, v40: true));
        builder.Add(new JsonDocFunction(withOptions: false, v40: true));
        builder.Add(new JsonDocFunction(withOptions: true, v40: true));
        builder.Add(new JsonToXmlFunction(withOptions: false, v40: true));
        builder.Add(new JsonToXmlFunction(withOptions: true, v40: true));
        builder.Add(new XmlToJsonFunction(withOptions: false, v40: true));
        builder.Add(new XmlToJsonFunction(withOptions: true, v40: true));
        builder.Add(new ParseJsonFunction(withOptions: false));
        builder.Add(new ParseJsonFunction(withOptions: true));
        builder.Add(new JsonDocFunction(withOptions: false));
        builder.Add(new JsonDocFunction(withOptions: true));
        builder.Add(new JsonToXmlFunction(withOptions: false));
        builder.Add(new JsonToXmlFunction(withOptions: true));
        builder.Add(new XmlToJsonFunction(withOptions: false));
        builder.Add(new XmlToJsonFunction(withOptions: true));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("json-doc", "item()?");
        builder.Declare("parse-json", "item()?");
        builder.Declare("json-to-xml", "document-node()?");
        builder.Declare("xml-to-json", "xs:string?");
    }
}
