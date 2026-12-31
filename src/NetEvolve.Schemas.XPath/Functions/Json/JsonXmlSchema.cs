namespace NetEvolve.Schemas.XPath.Functions.Json;

using System;
using System.IO;
using System.Text;

/// <summary>
/// The schema for the XML representation of JSON (Functions and Operators 4.0, <c>schema-for-json.xsd</c>), embedded unchanged. It is the schema
/// that <c>fn:json-to-xml</c> validates against under the option <c>validate</c> (#3485); it never reaches beyond the assembly, so the call needs
/// no resolver and no external access.
/// </summary>
internal static class JsonXmlSchema
{
    private const string ResourceName = "NetEvolve.Schemas.XPath.Functions.Json.schema-for-json.xsd";

    private static readonly Lazy<string> Source = new(Read);

    /// <summary>Gets the text of the schema.</summary>
    internal static string Text => Source.Value;

    private static string Read()
    {
        using var stream = typeof(JsonXmlSchema).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                "The embedded schema for the XML representation of JSON is missing."
            );
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
