namespace NetEvolve.Schemas.Xsd.Attributes.Declarations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>
/// The implicit global attribute declarations of the XML namespace (<c>xml:base</c>, <c>xml:id</c>, <c>xml:lang</c>,
/// <c>xml:space</c>) and of the XML Schema instance namespace (<c>xsi:type</c>, <c>xsi:nil</c>, <c>xsi:schemaLocation</c>,
/// <c>xsi:noNamespaceSchemaLocation</c>), with the types of the W3C <c>xml.xsd</c> and <c>XMLSchema-instance</c> schemas. A schema
/// may refer to them without importing the namespace; a declaration of an imported document takes precedence. They are created
/// once per version and shared, because they are immutable.
/// </summary>
internal static class XsdBuiltInAttributes
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private static readonly Lazy<Dictionary<XPathQName, AttributeDeclaration>> V10 = new(static () =>
        Create(XsdVersion.V10)
    );
    private static readonly Lazy<Dictionary<XPathQName, AttributeDeclaration>> V11 = new(static () =>
        Create(XsdVersion.V11)
    );

    /// <summary>Finds an implicit attribute declaration.</summary>
    /// <param name="version">The XSD version.</param>
    /// <param name="name">The expanded name.</param>
    /// <returns>The declaration, <see langword="null"/> when the name is not an implicit one.</returns>
    internal static AttributeDeclaration? Find(XsdVersion version, XPathQName name) =>
        (version == XsdVersion.V10 ? V10.Value : V11.Value).TryGetValue(name, out var declaration) ? declaration : null;

    private static Dictionary<XPathQName, AttributeDeclaration> Create(XsdVersion version)
    {
        var types = new Dictionary<string, SimpleTypeDefinition>(StringComparer.Ordinal);
        foreach (var type in XsdBuiltInTypes.For(version))
        {
            if (type is XsdBuiltInType { Kind: XsdComponentKind.SimpleType, Descriptor: { } descriptor } builtIn)
            {
                types[builtIn.Name.LocalName] = SimpleTypeDefinition.FromDatatype(builtIn.Name, default, descriptor);
            }
        }

        var reporter = new XsdIssueReporter(new ValidationIssueCollector(ValidationLimits.Default));
        var none = default(DocumentLocation);
        var noName = default(XPathQName);

        // xml:lang is a union of language and the empty string; xml:space restricts NCName to default and preserve.
        var empty = SimpleTypeDefinition.Restrict(
            noName,
            none,
            XsdDerivationMethod.None,
            types["string"],
            [new LexicalEnumerationFacet([string.Empty])],
            reporter
        )!;
        var lang = SimpleTypeDefinition.Union(
            noName,
            none,
            XsdDerivationMethod.None,
            [types["language"], empty],
            [],
            reporter
        )!;
        var space = SimpleTypeDefinition.Restrict(
            noName,
            none,
            XsdDerivationMethod.None,
            types["NCName"],
            [new LexicalEnumerationFacet(["default", "preserve"])],
            reporter
        )!;
        var uriList = SimpleTypeDefinition.List(noName, none, XsdDerivationMethod.None, types["anyURI"], [], reporter)!;

        var map = new Dictionary<XPathQName, AttributeDeclaration>(8);
        Add(map, XmlNamespace, "base", types["anyURI"]);
        Add(map, XmlNamespace, "id", types["ID"]);
        Add(map, XmlNamespace, "lang", lang);
        Add(map, XmlNamespace, "space", space);
        Add(map, XsiNamespace, "type", types["QName"]);
        Add(map, XsiNamespace, "nil", types["boolean"]);
        Add(map, XsiNamespace, "schemaLocation", uriList);
        Add(map, XsiNamespace, "noNamespaceSchemaLocation", types["anyURI"]);
        return map;
    }

    private static void Add(
        Dictionary<XPathQName, AttributeDeclaration> map,
        string ns,
        string local,
        SimpleTypeDefinition type
    )
    {
        var name = new XPathQName(ns, local);
        map.Add(name, AttributeDeclaration.BuiltIn(name, type));
    }
}
