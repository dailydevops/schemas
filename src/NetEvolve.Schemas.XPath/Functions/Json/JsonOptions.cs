namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Uris;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The options of <c>fn:parse-json</c> and <c>fn:json-doc</c> (Functions and Operators 3.1, 17.4.1), read from the option map.</summary>
/// <remarks>
/// Limitation: keys other than those of the specification are ignored, as the specification allows. Under XPath 4.0 the options
/// <c>number-format</c>, <c>retain-order</c>, and the option for the value of JSON null are read too, an empty option argument counts as the empty map, and an
/// option that the function does not define (<c>validate</c> for <c>fn:parse-json</c> and <c>fn:json-doc</c>, <c>number-parser</c>, <c>spec</c>) is XPTY0004 unless its name is an
/// <c>xs:QName</c> in a namespace; <c>retain-order</c> is checked and has no effect because a map keeps the order of its entries. A <c>fallback</c> together with
/// <c>escape</c> is FOJS0005 in both versions.
/// </remarks>
internal readonly struct JsonOptions
{
    /// <summary>Initializes a new instance of the <see cref="JsonOptions"/> struct.</summary>
    /// <param name="liberal">Whether the parser accepts the extensions of the liberal mode.</param>
    /// <param name="duplicates">What happens to a key that an object repeats.</param>
    /// <param name="escape">Whether escape sequences stay as written.</param>
    /// <param name="fallback">The function that replaces an invalid escape sequence, <see langword="null"/> for U+FFFD.</param>
    /// <param name="v40">Whether the XPath 4.0 rules apply.</param>
    /// <param name="nullValue">The value of JSON null under XPath 4.0.</param>
    /// <param name="numberFormat">The type of a JSON number under XPath 4.0.</param>
    /// <param name="numberParser">The function that converts the lexical form of a number under XPath 4.0, <see langword="null"/> to keep it.</param>
    /// <param name="validate">Whether the result of <c>fn:json-to-xml</c> is validated against the schema for the XML representation of JSON.</param>
    private JsonOptions(
        bool liberal,
        JsonDuplicates duplicates,
        bool escape,
        XdmFunction? fallback,
        bool v40 = false,
        XdmSequence nullValue = default,
        JsonNumberFormat numberFormat = JsonNumberFormat.Double,
        XdmFunction? numberParser = null,
        bool validate = false
    )
    {
        Liberal = liberal;
        Duplicates = duplicates;
        Escape = escape;
        Fallback = fallback;
        V40 = v40;
        NullValue = nullValue;
        NumberFormat = numberFormat;
        NumberParser = numberParser;
        Validate = validate;
    }

    /// <summary>Gets a value indicating whether <c>fn:json-to-xml</c> validates its result against the schema for the XML representation of JSON (XPath 4.0, <c>validate</c>).</summary>
    internal bool Validate { get; }

    /// <summary>Gets the function that converts the lexical form of a number for <c>fn:json-to-xml</c> under XPath 4.0, <see langword="null"/> to keep it.</summary>
    internal XdmFunction? NumberParser { get; }

    /// <summary>Gets a value indicating whether the XPath 4.0 rules apply: the permitted characters, the escape form, the null value, and the number format.</summary>
    internal bool V40 { get; }

    /// <summary>Gets the value of JSON null under XPath 4.0; the empty sequence by default.</summary>
    internal XdmSequence NullValue { get; }

    /// <summary>Gets the type of a JSON number under XPath 4.0.</summary>
    internal JsonNumberFormat NumberFormat { get; }

    /// <summary>Gets a value indicating whether the parser accepts trailing commas, raw control characters, unknown escapes, and leading zeros.</summary>
    internal bool Liberal { get; }

    /// <summary>Gets what happens to a key that an object repeats.</summary>
    internal JsonDuplicates Duplicates { get; }

    /// <summary>Gets a value indicating whether escape sequences stay as written in the strings.</summary>
    internal bool Escape { get; }

    /// <summary>Gets the function that replaces an invalid escape sequence, <see langword="null"/> for U+FFFD.</summary>
    internal XdmFunction? Fallback { get; }

    /// <summary>Reads the option map of a call.</summary>
    /// <param name="arguments">The arguments of the call; the option map is the second one when present.</param>
    /// <param name="toXml"><see langword="true"/> for <c>fn:json-to-xml</c>: <c>retain</c> is allowed and the default, <c>use-last</c> is not, and <c>validate</c> is read.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option has the wrong type (XPTY0004) or a value that is not allowed (FOJS0005).</exception>
    /// <param name="v40"><see langword="true"/> for the XPath 4.0 form of the function.</param>
    internal static JsonOptions Read(System.ReadOnlySpan<XdmSequence> arguments, bool toXml = false, bool v40 = false)
    {
        if (arguments.Length < 2 || (v40 && arguments[1].IsEmpty))
        {
            return v40
                    ? new JsonOptions(
                        false,
                        toXml ? JsonDuplicates.Retain : JsonDuplicates.UseFirst,
                        false,
                        null,
                        true,
                        XdmSequence.Empty
                    )
                : toXml ? new JsonOptions(false, JsonDuplicates.Retain, false, null)
                : default;
        }

        if (!XdmMap.TryRead(arguments[1], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (v40)
        {
            RejectUnknown(map!, toXml);
        }

        var liberal = false;
        var escape = false;
        var duplicates = toXml ? JsonDuplicates.Retain : JsonDuplicates.UseFirst;
        var duplicatesGiven = false;
        var validate = false;
        XdmFunction? fallback = null;
        var nullValue = XdmSequence.Empty;
        var numberFormat = JsonNumberFormat.Double;
        if (map!.TryGet(XdmItem.FromString("liberal"), out var value))
        {
            liberal = Flag(value);
        }

        if (map.TryGet(XdmItem.FromString("escape"), out value))
        {
            escape = Flag(value);
        }

        if (map.TryGet(XdmItem.FromString("duplicates"), out value))
        {
            duplicatesGiven = true;
            duplicates = Text(value) switch
            {
                "reject" => JsonDuplicates.Reject,
                "use-first" => JsonDuplicates.UseFirst,
                "use-last" when !toXml => JsonDuplicates.UseLast,
                "retain" when toXml => JsonDuplicates.Retain,
                _ => throw XPathErrors.Exception(XPathErrorCodes.FOJS0005),
            };
        }

        if (toXml && map.TryGet(XdmItem.FromString("validate"), out value) && Flag(value))
        {
            // XPath 3.1 and lower have no schema-aware processing for the function: the option stays FOJS0004 there.
            if (!v40)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0004);
            }

            validate = true;

            // Retained duplicates make the result invalid against the schema, so the option excludes them; the default is reject.
            if (duplicatesGiven && duplicates == JsonDuplicates.Retain)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0005);
            }

            if (!duplicatesGiven)
            {
                duplicates = JsonDuplicates.Reject;
            }
        }

        if (map.TryGet(XdmItem.FromString("fallback"), out value) && !(v40 && value.IsEmpty))
        {
            fallback =
                value.Count == 1 && value[0].TryGetFunction(out var function) && function!.Arity == 1
                    ? function
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        // Functions and Operators 3.1 and 4.0: a fallback function together with escape=true is an error.
        if (fallback is not null && escape)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOJS0005);
        }

        if (!v40)
        {
            return new JsonOptions(liberal, duplicates, escape, fallback);
        }

        if (map.TryGet(XdmItem.FromString("retain-order"), out value))
        {
            _ = Flag(value);
        }

        if (!toXml && map.TryGet(XdmItem.FromString("null"), out value))
        {
            nullValue = value.Count <= 1 ? value : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (!toXml && map.TryGet(XdmItem.FromString("number-format"), out value))
        {
            numberFormat = Text(value) switch
            {
                "double" => JsonNumberFormat.Double,
                "decimal" => JsonNumberFormat.Decimal,
                "adaptive" => JsonNumberFormat.Adaptive,
                _ => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
            };
        }

        return new JsonOptions(liberal, duplicates, escape, fallback, true, nullValue, numberFormat, null, validate);
    }

    // The option parameter conventions of XPath 4.0: an option name that the function does not define is a type error, unless it is an
    // xs:QName in a namespace (an option of an implementation). The name is a string, or an xs:untypedAtomic or xs:anyURI that compares equal to one.
    private static void RejectUnknown(XdmMap map, bool toXml)
    {
        var entries = map.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var key = entries[i].Key;
            if (key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(key, out var name) || !IsDefined(name!, toXml))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }

    // retain-order is not in the pinned draft, but this implementation accepts it (an option that the implementation recognizes).
    private static bool IsDefined(string name, bool toXml) =>
        name is "liberal" or "duplicates" or "escape" or "fallback" or "retain-order"
        || (toXml ? name == "validate" : name is "null" or "number-format");

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    // The function conversion rules: the value is atomized, and an xs:untypedAtomic or xs:anyURI is a string.
    private static string Text(in XdmSequence value)
    {
        var atomized = XPathAtomization.Atomize(in value);
        return atomized.Count == 1 && UriValues.TryGetText(atomized[0], out var text)
            ? text!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
