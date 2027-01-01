namespace NetEvolve.Schemas.XPath.Functions.QNames;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the QName and URI group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds the QName functions of section 11 of Functions and
/// Operators, the URI functions <c>resolve-uri</c>, <c>encode-for-uri</c>, <c>iri-to-uri</c>, and <c>escape-html-uri</c>, and the base URI functions
/// <c>base-uri</c> and <c>static-base-uri</c>.
/// </summary>
/// <remarks>
/// Limitation: the work package owns <c>Functions/QNames</c> only, so the URI functions live in this folder; the design names a
/// <c>Functions/Uri</c> group for them.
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

        builder.Add(new ResolveQNameFunction());
        builder.Add(new ExpandedQNameFunction());
        foreach (
            var versions in (XPathVersionMask[])[XPathVersionMask.V20, XPathVersionMask.V30 | XPathVersionMask.V31]
        )
        {
            builder.Add(new PrefixFromQNameFunction(versions));
            builder.Add(new LocalNameFromQNameFunction(versions));
            builder.Add(new NamespaceUriFromQNameFunction(versions));
        }
        // The XPath 4.0 instance comes first: an XPath 4.0 context also matches the XPath 3.1 mask, and the first match wins.
        builder.Add(new NamespaceUriForPrefixFunction(XPathVersionMask.V40));
        builder.Add(
            new NamespaceUriForPrefixFunction(XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31)
        );
        builder.Add(new InScopePrefixesFunction());
        // The XPath 4.0 instance comes first: an XPath 4.0 context also matches the XPath 3.1 mask, and the first match wins.
        builder.Add(new ResolveUriFunction(null, version40: true));
        builder.Add(new ResolveUriFunction());
        builder.Add(new BaseUriFunction());
        builder.Add(new StaticBaseUriFunction());
        builder.Add(new ParseQNameFunction());
        builder.Add(new ExpandedNameStringFunction());
        builder.Add(new InScopeNamespacesFunction());
        builder.Add(new UriEscapingFunction("encode-for-uri", UriEscaping.EncodeForUri));
        builder.Add(new UriEscapingFunction("iri-to-uri", UriEscaping.IriToUri));
        builder.Add(new UriEscapingFunction("escape-html-uri", UriEscaping.EscapeHtmlUri));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("resolve-QName", "xs:QName?");
        builder.Declare("QName", "xs:QName");
        builder.Declare("prefix-from-QName", "xs:NCName?");
        builder.Declare("local-name-from-QName", "xs:NCName?");
        builder.Declare("namespace-uri-from-QName", "xs:anyURI?");
        builder.Declare("namespace-uri-for-prefix", "xs:anyURI?");
        builder.Declare("in-scope-prefixes", "xs:string*");
        builder.Declare("resolve-uri", "xs:anyURI?");
        builder.Declare("base-uri", "xs:anyURI?");
        builder.Declare("static-base-uri", "xs:anyURI?");
        builder.Declare("parse-QName", "xs:QName?");
        builder.Declare("expanded-QName", "xs:string?");
        builder.Declare("in-scope-namespaces", "map((xs:NCName | enum('')), xs:anyURI)");
        builder.Declare("encode-for-uri", "xs:string");
        builder.Declare("iri-to-uri", "xs:string");
        builder.Declare("escape-html-uri", "xs:string");
    }
}
