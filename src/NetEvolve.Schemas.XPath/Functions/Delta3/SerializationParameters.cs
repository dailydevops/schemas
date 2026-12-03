namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The serialization parameters that <c>fn:serialize</c> reads (XSLT and XQuery Serialization 3.1, 3 and the
/// <c>output:serialization-parameters</c> element of Functions and Operators 3.1, 14.8): from a map, or from an element. The parameters
/// not listed here are read and ignored.
/// </summary>
internal sealed class SerializationParameters
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    /// <summary>The parameters of a call without a second argument, or with an empty one.</summary>
    public static SerializationParameters Default { get; } = new();

    /// <summary>Gets the output method.</summary>
    public SerializationMethod Method { get; private set; }

    /// <summary>Gets a value indicating whether the XML declaration is left out; the default is yes, as for the function.</summary>
    public bool OmitDeclaration { get; private set; } = true;

    /// <summary>Gets a value indicating whether whitespace may be added for readability.</summary>
    public bool Indent { get; private set; }

    /// <summary>Gets the string between adjacent items; <see langword="null"/> when the parameter is absent.</summary>
    public string? ItemSeparator { get; private set; }

    /// <summary>Gets a value indicating whether a JSON object may have two keys of the same string value.</summary>
    public bool AllowDuplicateNames { get; private set; }

    /// <summary>Gets the method that serializes the nodes of the json method.</summary>
    public SerializationMethod JsonNodeOutputMethod { get; private set; } = SerializationMethod.Xml;

    /// <summary>Gets the character map; <see langword="null"/> when none is given.</summary>
    public CharacterMap? CharacterMap { get; private set; }

    /// <summary>Creates the parameters of a node that is serialized inside another output method: no declaration, no other parameter.</summary>
    /// <param name="method">The method.</param>
    /// <returns>The parameters.</returns>
    public static SerializationParameters ForNode(SerializationMethod method) => new() { Method = method };

    /// <summary>Reads the parameters argument.</summary>
    /// <param name="argument">The second argument: empty, a map, or an <c>output:serialization-parameters</c> element.</param>
    /// <returns>The parameters.</returns>
    /// <exception cref="XPathException">A parameter is invalid (SEPM0016), has the wrong type (XPTY0004), or names an unsupported method (SESU0013).</exception>
    public static SerializationParameters Read(in XdmSequence argument)
    {
        var result = new SerializationParameters();
        if (argument.IsEmpty)
        {
            return result;
        }

        if (XdmMap.TryRead(in argument, out var map))
        {
            foreach (var entry in map!.Entries())
            {
                if (!entry.Key.TryGetString(out var key))
                {
                    throw SerializeErrors.InvalidParameter();
                }

                result.ApplyEntry(key!, entry.Value);
            }

            return result;
        }

        if (
            argument.Count == 1
            && argument[0].TryGetNode(out var root)
            && root.Kind == XdmNodeKind.Element
            && IsOutput(root, "serialization-parameters")
        )
        {
            for (var child = root.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
            {
                if (child.Kind == XdmNodeKind.Element && IsOutput(child, null))
                {
                    result.ApplyElement(child);
                }
            }

            return result;
        }

        throw SerializeErrors.InvalidParameter();
    }

    private static bool IsOutput(in XPathNode node, string? local) =>
        node.Tree!.Names.GetString(node.Name().NamespaceUri) == OutputNamespace
        && (local is null || node.Tree.Names.GetString(node.Name().Local) == local);

    private static bool? ParseBoolean(string raw) =>
        raw switch
        {
            "yes" or "true" or "1" => true,
            "no" or "false" or "0" => false,
            _ => null,
        };

    private static SerializationMethod ParseMethod(string? value, bool nodeMethod) =>
        value switch
        {
            "xml" => SerializationMethod.Xml,
            "text" => SerializationMethod.Text,
            "xhtml" => SerializationMethod.Xhtml,
            "html" => SerializationMethod.Html,
            "json" when !nodeMethod => SerializationMethod.Json,
            "adaptive" when !nodeMethod => SerializationMethod.Adaptive,
            null => throw SerializeErrors.InvalidParameter(),
            _ => throw SerializeErrors.UnsupportedMethod(),
        };

    // A parameter of a map: the value is a sequence that must have the type of the parameter, else XPTY0004.
    private void ApplyEntry(string key, in XdmSequence value)
    {
        // These parameters are declared with "?" (Functions and Operators 3.1, 14.8): the empty sequence stands for the default.
        if (
            value.Count == 0
            && key
                is "indent"
                    or "allow-duplicate-names"
                    or "item-separator"
                    or "json-node-output-method"
                    or "use-character-maps"
        )
        {
            return;
        }

        switch (key)
        {
            case "method" when value.Count == 1:
                _ = value[0].TryGetString(out var method);
                Method = ParseMethod(method, nodeMethod: false);
                break;
            case "method":
                // Keeps the earlier behavior: a value that is not one item is ignored.
                break;
            case "json-node-output-method":
                _ = ExactlyOne(in value).TryGetString(out var nodeMethod);
                JsonNodeOutputMethod = ParseMethod(nodeMethod, nodeMethod: true);
                break;
            case "omit-xml-declaration" when value.Count == 1:
                OmitDeclaration = value[0].TryGetBoolean(out var omit)
                    ? omit
                    : throw SerializeErrors.InvalidParameter();
                break;
            case "indent":
                Indent = Boolean(in value);
                break;
            case "allow-duplicate-names":
                AllowDuplicateNames = Boolean(in value);
                break;
            case "item-separator":
                ItemSeparator = ExactlyOne(in value).TryGetString(out var separator)
                    ? separator
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                break;
            case "use-character-maps":
                ReadCharacterMap(in value);
                break;
        }
    }

    private static XdmItem ExactlyOne(in XdmSequence value) =>
        value.Count == 1 ? value[0] : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static bool Boolean(in XdmSequence value) =>
        ExactlyOne(in value).TryGetBoolean(out var result)
            ? result
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private void ReadCharacterMap(in XdmSequence value)
    {
        if (!XdmMap.TryRead(in value, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var characters = new CharacterMap();
        foreach (var entry in map!.Entries())
        {
            if (
                !entry.Key.TryGetString(out var character) || !ExactlyOne(entry.Value).TryGetString(out var replacement)
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            characters.Add(character!, replacement!);
        }

        CharacterMap = characters;
    }

    // A parameter element: <output:name value="..."/>, or for use-character-maps the character-map children.
    private void ApplyElement(in XPathNode child)
    {
        var name = child.Tree!.Names.GetString(child.Name().Local);
        if (name == "use-character-maps")
        {
            ReadCharacterMapElement(child);
            return;
        }

        var attribute = child.FirstAttribute();
        while (!attribute.IsEmpty() && child.Tree.Names.GetString(attribute.Name().Local) != "value")
        {
            attribute = attribute.NextAttribute();
        }

        if (attribute.IsEmpty())
        {
            // Parameters such as cdata-section-elements carry content instead of a value; only the ones we read need one.
            if (
                name
                is "method"
                    or "omit-xml-declaration"
                    or "indent"
                    or "allow-duplicate-names"
                    or "item-separator"
                    or "json-node-output-method"
            )
            {
                throw SerializeErrors.InvalidParameter();
            }

            return;
        }

        var raw = attribute.StringValue();
        switch (name)
        {
            case "method":
                Method = ParseMethod(raw, nodeMethod: false);
                break;
            case "json-node-output-method":
                JsonNodeOutputMethod = ParseMethod(raw, nodeMethod: true);
                break;
            case "omit-xml-declaration":
                OmitDeclaration = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "indent":
                Indent = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "allow-duplicate-names":
                AllowDuplicateNames = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "item-separator":
                ItemSeparator = raw;
                break;
        }
    }

    private void ReadCharacterMapElement(in XPathNode element)
    {
        var characters = new CharacterMap();
        for (var entry = element.FirstChild(); !entry.IsEmpty(); entry = entry.NextSibling())
        {
            if (entry.Kind != XdmNodeKind.Element || !IsOutput(entry, "character-map"))
            {
                continue;
            }

            string? character = null;
            string? replacement = null;
            for (var attribute = entry.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
            {
                var attributeName = entry.Tree!.Names.GetString(attribute.Name().Local);
                if (attributeName == "character")
                {
                    character = attribute.StringValue();
                }
                else if (attributeName == "map-string")
                {
                    replacement = attribute.StringValue();
                }
            }

            characters.Add(
                character ?? throw SerializeErrors.InvalidParameter(),
                replacement ?? throw SerializeErrors.InvalidParameter()
            );
        }

        CharacterMap = characters;
    }
}
