namespace NetEvolve.Schemas.XPath.Functions.SchemaValidation;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.Uris;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Reads the option map of <c>fn:xsd-validator</c> (Functions and Operators 4.0) into <see cref="XPathXsdValidatorOptions"/>: <c>trust-external</c>,
/// <c>use-imported-schema</c>, <c>schema</c>, <c>target-namespace</c>, <c>schema-location</c>, <c>use-xsi-schema-location</c>, <c>xsd-version</c>,
/// <c>validation-mode</c>, <c>type</c>, <c>return-typed-node</c>, and <c>return-error-details</c>.
/// </summary>
/// <remarks>
/// A key without a namespace that is not an option, a key that is no string, and a value of the wrong type or of a value outside the enumeration
/// of <c>validation-mode</c> are XPTY0004, as for the other option maps; <c>by-type</c> without a <c>type</c> is XPTY0004 too. A key that is an
/// <c>xs:QName</c> in a namespace is ignored. An <c>xsd-version</c> of a number other than 1.0 and 1.1 is FODC0009. The type of an explicit
/// <c>validation-mode</c> of <c>strict</c> or <c>lax</c> together with <c>type</c> is ignored. A schema location that is no URI, or relative without a
/// static base URI, is FODC0015.
/// </remarks>
internal static class XsdValidatorOptionReader
{
    private const string XsdNamespace = "http://www.w3.org/2001/XMLSchema";

    /// <summary>Reads the option map.</summary>
    /// <param name="argument">The argument; the empty sequence stands for the empty map.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="context">The evaluation context, for the resolver, the limits, and the serialization of schema nodes.</param>
    /// <param name="resolver">The resolver for the schema assembly.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option is invalid (XPTY0004), unsupported (FODC0009), or names a schema location that cannot be used (FODC0015).</exception>
    internal static XPathXsdValidatorOptions Read(
        in XdmSequence argument,
        string? staticBaseUri,
        XPathEvaluationContext context,
        out IResourceResolver? resolver
    )
    {
        var trust = false;
        var useImported = true;
        var useXsi = false;
        var xsd11 = false;
        var returnTyped = true;
        var returnErrors = false;
        string? mode = null;
        XdmQName? type = null;
        var schemas = new List<XPathXsdSchemaDocument>();
        var locations = new List<string>();
        var namespaces = new List<string>();
        var unsupported = false;
        var badLocation = false;

        if (!argument.IsEmpty)
        {
            if (!XdmMap.TryRead(argument, out var map))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var entries = map!.Entries();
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

                if (!UriValues.TryGetText(key, out var name))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                switch (name)
                {
                    case "trust-external":
                        trust = Flag(value);
                        break;
                    case "use-imported-schema":
                        useImported = Flag(value);
                        break;
                    case "use-xsi-schema-location":
                        useXsi = Flag(value);
                        break;
                    case "return-typed-node":
                        returnTyped = Flag(value);
                        break;
                    case "return-error-details":
                        returnErrors = Flag(value);
                        break;
                    case "schema":
                        for (var j = 0; j < value.Count; j++)
                        {
                            schemas.Add(SchemaDocument(value[j], context));
                        }

                        break;
                    case "target-namespace":
                        for (var j = 0; j < value.Count; j++)
                        {
                            namespaces.Add(UriValues.Text(value[j]));
                        }

                        break;
                    case "schema-location":
                        for (var j = 0; j < value.Count; j++)
                        {
                            var reference = UriValues.Text(value[j]);
                            var status = ResourceUris.Resolve(reference, staticBaseUri, out var absolute);
                            if (status == ResourceUriStatus.Resolved)
                            {
                                locations.Add(absolute!);
                            }
                            else
                            {
                                badLocation = true;
                            }
                        }

                        break;
                    case "xsd-version":
                        unsupported |= !Version(value, out xsd11);
                        break;
                    case "validation-mode":
                        mode = Text(value);
                        if (mode is not ("strict" or "lax" or "by-type"))
                        {
                            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                        }

                        break;
                    case "type":
                        if (value.Count > 1 || (value.Count == 1 && !value[0].TryGetQName(out type)))
                        {
                            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                        }

                        break;
                    default:
                        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
            }
        }

        if (mode == "by-type" && type is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (unsupported)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
        }

        if (badLocation)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0015);
        }

        var inner = context.ResourceResolver;
        resolver = inner is null
            ? null
            : new GatedSchemaResolver(inner, trust, locations, context.MaxExternalResources);
        return new XPathXsdValidatorOptions
        {
            UseImportedSchema = useImported,
            Schemas = schemas,
            SchemaLocations = locations,
            TargetNamespaces = namespaces,
            UseXsiSchemaLocation = useXsi,
            HintResolver =
                useXsi && trust && inner is not null
                    ? new GatedSchemaResolver(inner, true, locations, context.MaxExternalResources)
                    : DenyAllResourceResolver.Instance,
            RequiresXsd11 = xsd11,
            Mode = mode switch
            {
                "lax" => XPathXsdMode.Lax,
                "strict" => XPathXsdMode.Strict,
                "by-type" => XPathXsdMode.ByType,
                _ => type is null ? XPathXsdMode.Strict : XPathXsdMode.ByType,
            },
            TypeNamespace = type?.Name.NamespaceName,
            TypeLocalName = type?.Name.LocalName,
            ReturnTypedNode = returnTyped,
            ReturnErrorDetails = returnErrors,
        };
    }

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 ? UriValues.Boolean(value[0]) : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static string Text(in XdmSequence value) =>
        value.Count == 1 ? UriValues.Text(value[0]) : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    // 1.0 and 1.1 are the versions of XSD; the value is a decimal, so an integer and a double are accepted as one. A number of another value is
    // FODC0009; anything that is no number is XPTY0004.
    private static bool Version(in XdmSequence value, out bool xsd11)
    {
        xsd11 = false;
        if (value.Count != 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        string text;
        if (value[0].TryGetInteger(out var whole))
        {
            text = whole.ToString(CultureInfo.InvariantCulture);
        }
        else if (value[0].TryGetUntypedAtomic(out var untyped))
        {
            text = untyped!.Trim();
        }
        else if (value[0].TryGetDecimal(out var number))
        {
            text = number.ToString();
        }
        else if (value[0].TryGetDouble(out var real))
        {
            text = real.ToString("R", CultureInfo.InvariantCulture);
        }
        else
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        switch (text)
        {
            case "1":
            case "1.0":
                return true;
            case "1.1":
                xsd11 = true;
                return true;
            default:
                return false;
        }
    }

    // An element(xs:schema) node, serialized with the namespaces in scope, because QNames in attribute values need them.
    private static XPathXsdSchemaDocument SchemaDocument(in XdmItem item, XPathEvaluationContext context)
    {
        if (
            !item.TryGetNode(out var node)
            || node.Kind != XdmNodeKind.Element
            || !string.Equals(
                node.Tree!.Names.GetString(node.Name().NamespaceUri),
                XsdNamespace,
                StringComparison.Ordinal
            )
            || !string.Equals(node.Tree!.Names.GetString(node.Name().Local), "schema", StringComparison.Ordinal)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var text = SerializeFunction.SerializeItems(
            XdmSequence.Create(item),
            SerializationParameters.Default,
            context.Limits
        );
        return new XPathXsdSchemaDocument(text, node.BaseUri()?.OriginalString);
    }
}
