namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The option map of <c>fn:parse-uri</c> and <c>fn:build-uri</c> (Functions and Operators 4.0): every value is one <c>xs:boolean</c> (an <c>xs:untypedAtomic</c> value is cast), and a key that the function does not know is an error unless it is an <c>xs:QName</c> in a namespace, as the option parameter conventions say.</summary>
internal readonly struct UriOptions
{
    private UriOptions(bool allowDeprecated, bool omitDefaultPorts, bool uncPath)
    {
        AllowDeprecated = allowDeprecated;
        OmitDefaultPorts = omitDefaultPorts;
        UncPath = uncPath;
    }

    /// <summary>Gets the option <c>allow-deprecated-features</c>.</summary>
    internal bool AllowDeprecated { get; }

    /// <summary>Gets the option <c>omit-default-ports</c>.</summary>
    internal bool OmitDefaultPorts { get; }

    /// <summary>Gets the option <c>unc-path</c>.</summary>
    internal bool UncPath { get; }

    /// <summary>Reads an option map.</summary>
    /// <param name="argument">The argument; the empty sequence stands for the empty map.</param>
    /// <param name="acceptsUncPath">Whether the function knows the option <c>unc-path</c> (<c>fn:parse-uri</c> does, <c>fn:build-uri</c> does not).</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">The argument is no map, a key is no string or unknown, or a value is no single boolean (XPTY0004).</exception>
    internal static UriOptions Read(in XdmSequence argument, bool acceptsUncPath)
    {
        if (argument.IsEmpty)
        {
            return default;
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var allowDeprecated = false;
        var omitDefaultPorts = false;
        var uncPath = false;
        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            // The option parameter conventions: a key that is an xs:QName in a namespace is an option of the implementation, which this one ignores;
            // any other key must equal the name of an option as a string, so xs:untypedAtomic and xs:anyURI keys are as good as xs:string.
            if (entries[i].Key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(entries[i].Key, out var key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var value = entries[i].Value;
            if (value.Count != 1)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var flag = UriValues.Boolean(value[0]);

            if (string.Equals(key, "allow-deprecated-features", StringComparison.Ordinal))
            {
                allowDeprecated = flag;
            }
            else if (string.Equals(key, "omit-default-ports", StringComparison.Ordinal))
            {
                omitDefaultPorts = flag;
            }
            else if (acceptsUncPath && string.Equals(key, "unc-path", StringComparison.Ordinal))
            {
                uncPath = flag;
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        return new UriOptions(allowDeprecated, omitDefaultPorts, uncPath);
    }
}
