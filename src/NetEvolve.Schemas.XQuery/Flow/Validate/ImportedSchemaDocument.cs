namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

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

    // The library reader with its defaults: a document type declaration is not processed and nothing external is read, so the check reads only the text it is given.
    private static bool DeclaresNamespace(string text, string importedNamespace)
    {
        XmlDocumentTree tree;
        try
        {
            tree = XmlDocumentLoader.Load(text.AsSpan());
        }
        catch (XmlParseException)
        {
            return false;
        }

        var names = tree.Names;
        var root = tree.Document.FirstChild;
        while (!root.IsEmpty && root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        if (
            root.IsEmpty
            || !string.Equals(names.GetString(root.Name.Local), "schema", StringComparison.Ordinal)
            || root.Name.NamespaceUri.IsEmpty
            || !string.Equals(names.GetString(root.Name.NamespaceUri), SchemaNamespace, StringComparison.Ordinal)
        )
        {
            return false;
        }

        var declared = string.Empty;
        for (var attribute = root.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (
                attribute.Name.NamespaceUri.IsEmpty
                && string.Equals(names.GetString(attribute.Name.Local), "targetNamespace", StringComparison.Ordinal)
            )
            {
                declared = attribute.StringValue;
            }
        }

        return string.Equals(declared, importedNamespace, StringComparison.Ordinal);
    }
}
