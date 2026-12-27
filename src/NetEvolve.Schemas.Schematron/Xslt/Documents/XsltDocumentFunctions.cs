namespace NetEvolve.Schemas.Schematron.Xslt.Documents;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The functions of XSLT 2.0, 16.1 and 16.2 for the expressions of one schema: <c>document</c>, and <c>doc</c>, <c>doc-available</c>,
/// <c>unparsed-text</c>, and <c>unparsed-text-available</c> of the XPath package bound to the schema base URI, so that a relative reference
/// resolves against the schema and not against the instance. Every function loads through the resolver of the evaluation context,
/// which denies by default, and shares the one document pool of that context, so <c>document</c> and <c>fn:doc</c> agree on a node.
/// </summary>
internal static class XsltDocumentFunctions
{
    /// <summary>Creates the functions.</summary>
    /// <param name="schemaBaseUri">The schema base URI, <see langword="null"/> for none; a relative reference then cannot be resolved.</param>
    /// <param name="xpath40"><see langword="true"/> under <c>xslt4</c>: <c>document</c> takes an option map and <c>doc</c> has the two-argument form.</param>
    /// <returns>The functions.</returns>
    internal static XPathFunction[] Create(StaticBase schemaBaseUri, bool xpath40 = false) =>
        [
            new XsltDocumentFunction(schemaBaseUri, xpath40),
            new SchemaBoundFunction("doc", 1, 1, schemaBaseUri),
            .. xpath40
                ? [new SchemaBoundFunction("doc", 2, 2, schemaBaseUri, XPathVersion.V40)]
                : Array.Empty<XPathFunction>(),
            new SchemaBoundFunction("doc-available", 1, 1, schemaBaseUri),
            new SchemaBoundFunction("unparsed-text", 1, 2, schemaBaseUri),
            new SchemaBoundFunction("unparsed-text-available", 1, 2, schemaBaseUri),
        ];

    private static XPathFunction[] TwoArgumentDoc(StaticBase schemaBaseUri, bool xpath40) =>
        xpath40 ? [new SchemaBoundFunction("doc", 2, 2, schemaBaseUri, XPathVersion.V40)] : [];
}
