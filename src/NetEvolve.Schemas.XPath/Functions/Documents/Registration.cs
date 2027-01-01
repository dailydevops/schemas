namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the document group: its module initializer stages <see cref="Register"/> into the default catalog (#123,
/// AP8, option B), so no shared list names the group. The group holds <c>fn:doc</c>, <c>fn:doc-available</c>, <c>fn:collection</c>, <c>fn:uri-collection</c>, and
/// the text functions <c>fn:unparsed-binary</c> (XPath 4.0), <c>fn:unparsed-text</c>, <c>fn:unparsed-text-available</c>, and <c>fn:unparsed-text-lines</c>, and <c>fn:id</c> and
/// <c>fn:idref</c>.
/// </summary>
/// <remarks>
/// <c>fn:unparsed-text</c> and <c>fn:unparsed-text-available</c> are registered twice with disjoint version masks: for XPath 3.0 and
/// 3.1 without a host flag, and for XPath 2.0 under <see cref="Api.XPathHostRequirements.Xslt20Host"/>. <c>fn:unparsed-text-lines</c> is
/// XPath 3.0 and later only.
/// </remarks>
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

        // The version 4.0 forms come first: XPath 4.0 sees the functions of XPath 3.1 as well, and the first match wins.
        builder.Add(new DocFunction(false, version40: true));
        builder.Add(new DocFunction());
        builder.Add(new DocFunction(true));
        builder.Add(new DocAvailableFunction(false, version40: true));
        builder.Add(new DocAvailableFunction());
        builder.Add(new DocAvailableFunction(true));
        builder.Add(new CollectionFunction());
        builder.Add(new CollectionFunction(true));
        builder.Add(new UriCollectionFunction());
        builder.Add(new UriCollectionFunction(true));

        // The XPath 4.0 forms come first: a 4.0 static context also matches the version mask of 3.1, and the first match wins.
        builder.Add(new UnparsedTextFunction(true));
        builder.Add(new UnparsedTextFunction());
        builder.Add(new Xslt20UnparsedTextFunction());
        builder.Add(new UnparsedTextAvailableFunction(true));
        builder.Add(new UnparsedTextAvailableFunction());
        builder.Add(new Xslt20UnparsedTextAvailableFunction());
        builder.Add(new UnparsedTextLinesFunction(true));
        builder.Add(new UnparsedTextLinesFunction());
        builder.Add(new UnparsedBinaryFunction());
        builder.Add(new IdFunction());
        builder.Add(new IdRefFunction());
        builder.Add(new ElementWithIdFunction());
        builder.Add(new UnparsedEntityFunction(false));
        builder.Add(new UnparsedEntityFunction(true));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("doc", "document-node()?");
        builder.DeclareParameter("doc", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("doc-available", "xs:boolean");
        builder.DeclareParameter("doc-available", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("collection", "item()*");
        builder.DeclareParameter("collection", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("uri-collection", "xs:anyURI*");
        builder.DeclareParameter("uri-collection", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("unparsed-text", "xs:string?");
        builder.DeclareParameter("unparsed-text", 1, "(xs:string | map(*))?", XPathVersionMask.V40);
        builder.Declare("unparsed-text-available", "xs:boolean");
        builder.DeclareParameter("unparsed-text-available", 1, "(xs:string | map(*))?", XPathVersionMask.V40);
        builder.Declare("unparsed-text-lines", "xs:string*");
        builder.DeclareParameter("unparsed-text-lines", 1, "(xs:string | map(*))?", XPathVersionMask.V40);
        builder.Declare("unparsed-binary", "xs:base64Binary?");
        builder.Declare("id", "element()*");
        builder.Declare("idref", "node()*");
        builder.Declare("element-with-id", "element()*");
        builder.Declare("unparsed-entity-uri", "xs:anyURI");
        builder.Declare("unparsed-entity-public-id", "xs:string?");
    }
}
