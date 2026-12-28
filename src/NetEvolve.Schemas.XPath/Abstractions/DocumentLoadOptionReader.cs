namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Reads the option map of <c>fn:doc</c> and <c>document()</c> (XPath 4.0 Functions and Operators, <c>fn:doc</c>; XSLT 4.0, <c>document</c>)
/// into <see cref="XPathDocumentLoadOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// Errors: XPTY0004 for a key without a namespace that the function does not know, for a key that is no string or <c>xs:QName</c>, and for
/// a value of the wrong type, including a <c>strip-space</c> value outside <c>all</c>, <c>none</c>, and <c>conditional</c>. FODC0009 for the
/// <c>xsd-validation</c> mode <c>type …</c>, which the loader does not support, and FODC0008 for a value that is no mode. <c>strict</c>
/// and <c>lax</c> are read into the options; the load decides whether a validator can honor them.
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
    /// <exception cref="XPathException">A key or a value is invalid (XPTY0004), or <c>xsd-validation</c> names a type (FODC0009).</exception>
    internal static XPathDocumentLoadOptions Read(XdmMap map, bool forDocument, out string? baseUri)
    {
        ArgumentNullException.ThrowIfNull(map);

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
                case "trust-external":
                    options = options.WithTrustExternal(Flag(value));
                    break;
                case "dtd-validation":
                    options = options.WithDtdValidation(Flag(value));
                    break;
                case "xinclude":
                    options = options.WithXInclude(Flag(value));
                    break;
                case "use-xsi-schema-location":
                    options = options.WithUseXsiSchemaLocation(Flag(value));
                    break;
                case "retain-location":
                    options = options.WithRetainLocation(Flag(value));
                    break;
                case "strip-space":
                    options = options.WithStripSpace(StripSpace(value));
                    break;
                case "stable":
                    _ = Flag(value);
                    break;
                case "xsd-validation":
                    options = options.WithXsdValidation(XsdValidation(Text(value)));
                    break;
                case "base-uri" when forDocument:
                    baseUri = Text(value, allowAnyUri: true);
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

    private static XPathSchemaValidation XsdValidation(string mode)
    {
        switch (mode)
        {
            case "skip":
                return XPathSchemaValidation.Skip;
            case "strict":
                return XPathSchemaValidation.Strict;
            case "lax":
                return XPathSchemaValidation.Lax;
            default:
                // type Q{uri}local is a valid value that the loader cannot honor yet; anything else is invalid.
                var named = mode.StartsWith("type ", StringComparison.Ordinal) && mode.Length > 5;
                throw XPathErrors.Exception(named ? XPathErrorCodes.FODC0009 : XPathErrorCodes.FODC0008);
        }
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
