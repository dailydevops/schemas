namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The function whose option map <see cref="DocumentLoadOptionReader"/> reads; each one has its own set of keys.</summary>
internal enum DocumentOptionsOf
{
    /// <summary><c>fn:doc</c> and <c>fn:doc-available</c>.</summary>
    Doc,

    /// <summary><c>document()</c>, which also knows <c>base-uri</c> and <c>schema</c>.</summary>
    Document,

    /// <summary><c>fn:parse-xml</c>: the options of <c>fn:doc</c> and <c>base-uri</c>.</summary>
    ParseXml,

    /// <summary><c>fn:parse-xml-fragment</c>: <c>base-uri</c>, <c>strip-space</c>, and <c>retain-location</c> only.</summary>
    ParseXmlFragment,
}

/// <summary>
/// Reads the option map of <c>fn:doc</c> and <c>document()</c> (XPath 4.0 Functions and Operators, <c>fn:doc</c>; XSLT 4.0, <c>document</c>)
/// into <see cref="XPathDocumentLoadOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// Errors: XPTY0004 for a key without a namespace that the function does not know, for a key that is no string or <c>xs:QName</c>, and for
/// a value of the wrong type, including a <c>strip-space</c> value outside <c>all</c>, <c>none</c>, and <c>conditional</c>. FODC0008 for an
/// <c>xsd-validation</c> value that is no mode: the modes are <c>skip</c>, <c>strict</c>, <c>lax</c>, and <c>type Q{uri}local</c> (not the types
/// <c>xs:untyped</c> and <c>xs:untypedAtomic</c>, which request no validation). The modes are read into the options; the load decides
/// whether a validator can honor them (FODC0009) and whether a type exists (FODC0008).
/// </para>
/// <para>
/// Limitations: a key that is an <c>xs:QName</c> in a namespace is ignored, as the option conventions allow. <c>stable</c> is accepted with
/// either value, because the pool makes every load stable; <c>schema</c> is accepted and ignored, because the loader has no schema import
/// path yet. An option never widens what the resolver serves.
/// </para>
/// </remarks>
internal static class DocumentLoadOptionReader
{
    /// <summary>Reads an option map.</summary>
    /// <param name="map">The option map.</param>
    /// <param name="forDocument"><see langword="true"/> for <c>document()</c>, which also knows <c>base-uri</c> and <c>schema</c>.</param>
    /// <param name="baseUri">The value of <c>base-uri</c>, <see langword="null"/> when it is absent.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">A key or a value is invalid (XPTY0004), or <c>xsd-validation</c> is no mode (FODC0008).</exception>
    internal static XPathDocumentLoadOptions Read(XdmMap map, bool forDocument, out string? baseUri) =>
        Read(map, forDocument ? DocumentOptionsOf.Document : DocumentOptionsOf.Doc, out baseUri);

    /// <summary>Reads an option map for one function.</summary>
    /// <param name="map">The option map.</param>
    /// <param name="function">The function whose options the map holds.</param>
    /// <param name="baseUri">The value of <c>base-uri</c>, <see langword="null"/> when it is absent.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">A key or a value is invalid (XPTY0004), or <c>xsd-validation</c> is no mode (FODC0008).</exception>
    internal static XPathDocumentLoadOptions Read(XdmMap map, DocumentOptionsOf function, out string? baseUri)
    {
        ArgumentNullException.ThrowIfNull(map);

        // fn:parse-xml-fragment knows base-uri, strip-space, and retain-location only: no DTD, XInclude, schema, or external resource.
        var fragment = function == DocumentOptionsOf.ParseXmlFragment;
        var forDocument = function == DocumentOptionsOf.Document;
        var withBaseUri = forDocument || function is DocumentOptionsOf.ParseXml or DocumentOptionsOf.ParseXmlFragment;

        baseUri = null;
        var options = XPathDocumentLoadOptions.Default;
        var entries = map.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var key = entries[i].Key;
            var value = entries[i].Value;
            if (key.TryGetQName(out var qname))
            {
                if (string.IsNullOrEmpty(qname!.Name.NamespaceName))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                continue;
            }

            if (!key.TryGetString(out var name))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            switch (name)
            {
                case "retain-location":
                    options = options.WithRetainLocation(Flag(value));
                    break;
                case "strip-space":
                    options = options.WithStripSpace(StripSpace(value));
                    break;
                case "base-uri" when withBaseUri:
                    baseUri = Text(value, allowAnyUri: true);
                    break;
                case "trust-external" when !fragment:
                    options = options.WithTrustExternal(Flag(value));
                    break;
                case "dtd-validation" when !fragment:
                    options = options.WithDtdValidation(Flag(value));
                    break;
                case "xinclude" when !fragment:
                    options = options.WithXInclude(Flag(value));
                    break;
                case "use-xsi-schema-location" when !fragment:
                    options = options.WithUseXsiSchemaLocation(Flag(value));
                    break;
                case "stable" when !fragment:
                    _ = Flag(value);
                    break;
                case "xsd-validation" when !fragment:
                    options = XsdValidation(options, Text(value));
                    break;
                case "schema" when forDocument:
                    _ = Text(value);
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        return options;
    }

    private static XPathDocumentLoadOptions XsdValidation(XPathDocumentLoadOptions options, string mode)
    {
        switch (mode)
        {
            case "skip":
                return options.WithXsdValidation(XPathSchemaValidation.Skip);
            case "strict":
                return options.WithXsdValidation(XPathSchemaValidation.Strict);
            case "lax":
                return options.WithXsdValidation(XPathSchemaValidation.Lax);
            default:
                // type Q{uri}local: any other value is invalid. The built-in types xs:untyped and xs:untypedAtomic request no validation, so they
                // are no value of the option; a type that the schema does not define is FODC0008 when the document is loaded.
                if (
                    mode.StartsWith("type ", StringComparison.Ordinal)
                    && TryParseExpandedName(mode.Substring(5).Trim(), out var name)
                    && !IsUntyped(name)
                )
                {
                    return options.WithXsdType(name);
                }

                throw XPathErrors.Exception(XPathErrorCodes.FODC0008);
        }
    }

    private static bool IsUntyped(XPathQName name) =>
        string.Equals(name.NamespaceName, "http://www.w3.org/2001/XMLSchema", StringComparison.Ordinal)
        && name.LocalName is "untyped" or "untypedAtomic";

    // Q{uri}local: the URI may be empty; the local name is a non-empty name without a colon, a brace, or white space.
    private static bool TryParseExpandedName(string text, out XPathQName name)
    {
        name = default;
        if (!text.StartsWith("Q{", StringComparison.Ordinal))
        {
            return false;
        }

        var close = text.AsSpan().IndexOf('}');
        if (close < 0 || close == text.Length - 1)
        {
            return false;
        }

        var uri = text.Substring(2, close - 2);
        var local = text.Substring(close + 1);
        if (uri.AsSpan().IndexOf('{') >= 0 || local.IndexOfAny([':', '{', '}', ' ', '\t', '\r', '\n']) >= 0)
        {
            return false;
        }

        name = new XPathQName(uri, local);
        return true;
    }

    private static bool Flag(in XdmSequence value)
    {
        if (value.Count == 1 && value[0].TryGetBoolean(out var flag))
        {
            return flag;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static string Text(in XdmSequence value, bool allowAnyUri = false)
    {
        if (value.Count == 1)
        {
            if (value[0].TryGetString(out var text))
            {
                return text!;
            }

            if (allowAnyUri && value[0].TryGetAnyUri(out var uri))
            {
                return uri!;
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static XPathSpaceStripping StripSpace(in XdmSequence value) =>
        Text(value) switch
        {
            "all" => XPathSpaceStripping.All,
            "none" => XPathSpaceStripping.None,
            "conditional" => XPathSpaceStripping.Conditional,
            _ => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
        };
}
