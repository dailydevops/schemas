namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System;
using System.IO;
using System.Xml;

/// <summary>A schema document that the host resolver returned for an <c>import schema</c> declaration, with the result of checking its target namespace against the import.</summary>
internal sealed class ImportedSchemaDocument
{
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    /// <summary>Initializes a new instance of the <see cref="ImportedSchemaDocument"/> class.</summary>
    /// <param name="text">The document.</param>
    /// <param name="importedNamespace">The target namespace of the import; empty for none.</param>
    public ImportedSchemaDocument(string text, string importedNamespace)
    {
        Text = text;
        MatchesImport = DeclaresNamespace(text, importedNamespace);
    }

    /// <summary>Gets the document.</summary>
    public string Text { get; }

    /// <summary>Gets a value indicating whether the document is a schema whose target namespace is the one of the import; a document that is not well-formed is not.</summary>
    public bool MatchesImport { get; }

    // Reads the root element only. A document type declaration is prohibited and no resolver is set, so the check reads nothing but the text it is given.
    private static bool DeclaresNamespace(string text, string importedNamespace)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true,
        };
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                return string.Equals(reader.NamespaceURI, SchemaNamespace, StringComparison.Ordinal)
                    && string.Equals(reader.LocalName, "schema", StringComparison.Ordinal)
                    && string.Equals(
                        reader.GetAttribute("targetNamespace") ?? string.Empty,
                        importedNamespace,
                        StringComparison.Ordinal
                    );
            }
        }
        catch (XmlException)
        {
            return false;
        }

        return false;
    }
}
