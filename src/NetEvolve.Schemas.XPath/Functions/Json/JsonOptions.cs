namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The options of <c>fn:parse-json</c> and <c>fn:json-doc</c> (Functions and Operators 3.1, 17.4.1), read from the option map.</summary>
/// <remarks>Limitation: keys other than the four of the specification are ignored, as the specification allows.</remarks>
internal readonly struct JsonOptions
{
    /// <summary>Initializes a new instance of the <see cref="JsonOptions"/> struct.</summary>
    /// <param name="liberal">Whether the parser accepts the extensions of the liberal mode.</param>
    /// <param name="duplicates">What happens to a key that an object repeats.</param>
    /// <param name="escape">Whether escape sequences stay as written.</param>
    /// <param name="fallback">The function that replaces an invalid escape sequence, <see langword="null"/> for U+FFFD.</param>
    private JsonOptions(bool liberal, JsonDuplicates duplicates, bool escape, XdmFunction? fallback)
    {
        Liberal = liberal;
        Duplicates = duplicates;
        Escape = escape;
        Fallback = fallback;
    }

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
    internal static JsonOptions Read(System.ReadOnlySpan<XdmSequence> arguments, bool toXml = false)
    {
        if (arguments.Length < 2)
        {
            return toXml ? new JsonOptions(false, JsonDuplicates.Retain, false, null) : default;
        }

        if (!XdmMap.TryRead(arguments[1], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var liberal = false;
        var escape = false;
        var duplicates = toXml ? JsonDuplicates.Retain : JsonDuplicates.UseFirst;
        XdmFunction? fallback = null;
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
            throw XPathErrors.Exception(XPathErrorCodes.FOJS0004);
        }

        if (map.TryGet(XdmItem.FromString("fallback"), out value))
        {
            fallback =
                value.Count == 1 && value[0].TryGetFunction(out var function) && function!.Arity == 1
                    ? function
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return new JsonOptions(liberal, duplicates, escape, fallback);
    }

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static string Text(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetString(out var text)
            ? text!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
