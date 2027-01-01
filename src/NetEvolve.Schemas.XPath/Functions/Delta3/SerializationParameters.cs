namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.QNames;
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
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>The parameters of a call without a second argument, or with an empty one.</summary>
    public static SerializationParameters Default { get; } = new();

    private SerializationProfile _profile;

    /// <summary>Gets a value indicating whether these are the parameters of the XPath 4.0 function, which writes the control characters of XPath 4.0 strings as the markup methods require (#3470).</summary>
    internal bool IsVersion40 => _profile == SerializationProfile.V40;

    /// <summary>Gets the output method.</summary>
    public SerializationMethod Method { get; private set; }

    /// <summary>Gets a value indicating whether the XML declaration is left out; the default is yes, as for the function.</summary>
    public bool OmitDeclaration { get; private set; } = true;

    /// <summary>Gets the version in the XML declaration; <see langword="null"/> for the default <c>1.0</c>.</summary>
    public string? Version { get; private set; }

    /// <summary>Gets the <c>standalone</c> pseudo-attribute of the XML declaration; <see langword="null"/> when it is left out.</summary>
    public bool? Standalone { get; private set; }

    /// <summary>Gets the public identifier of the document type declaration; <see langword="null"/> when absent.</summary>
    public string? DoctypePublic { get; private set; }

    /// <summary>Gets the system identifier of the document type declaration; <see langword="null"/> when absent.</summary>
    public string? DoctypeSystem { get; private set; }

    /// <summary>Gets a value indicating whether the requested HTML version is 5 or later; the default is yes (<c>html-version</c>).</summary>
    public bool Html5 { get; private set; } = true;

    /// <summary>Gets a value indicating whether the html and xhtml methods add a content-type <c>meta</c> element; the default is yes.</summary>
    public bool IncludeContentType { get; private set; } = true;

    /// <summary>Gets the media type written in the content-type <c>meta</c> element; <see langword="null"/> for the default of the method.</summary>
    public string? MediaType { get; private set; }

    /// <summary>Gets a value indicating whether the html and xhtml methods escape the URI attributes; the default is yes.</summary>
    public bool EscapeUriAttributes { get; private set; } = true;

    /// <summary>
    /// Gets a value indicating whether the xml and xhtml methods of version 1.1 undeclare the prefixes a child does not have in scope
    /// (<c>undeclare-prefixes</c>); the default is no.
    /// </summary>
    public bool UndeclarePrefixes { get; private set; }

    /// <summary>Gets a value indicating whether whitespace may be added for readability.</summary>
    public bool Indent { get; private set; }

    /// <summary>Gets the string between adjacent items; <see langword="null"/> when the parameter is absent.</summary>
    public string? ItemSeparator { get; private set; }

    /// <summary>Gets a value indicating whether a JSON object may have two keys of the same string value.</summary>
    public bool AllowDuplicateNames { get; private set; }

    /// <summary>Gets the method that serializes the nodes of the json method.</summary>
    public SerializationMethod JsonNodeOutputMethod { get; private set; } = SerializationMethod.Xml;

    /// <summary>Gets the name of the encoding as written in the XML declaration; <see langword="null"/> for the default <c>UTF-8</c>.</summary>
    public string? EncodingName { get; private set; }

    /// <summary>Gets a value indicating whether the parameter <c>byte-order-mark</c> is true; only the file functions that write the serialized octets act on it.</summary>
    public bool ByteOrderMark { get; private set; }

    /// <summary>Gets the encoding that limits the characters of the result; <see langword="null"/> when it holds every character.</summary>
    public Encoding? Encoding { get; private set; }

    /// <summary>Gets the normalization form of the result; <see langword="null"/> for none.</summary>
    public NormalizationForm? NormalizationForm { get; private set; }

    /// <summary>Gets the character map; <see langword="null"/> when none is given.</summary>
    public CharacterMap? CharacterMap { get; private set; }

    /// <summary>Gets the elements whose text children are written as CDATA sections, as <c>Q{uri}local</c> keys; <see langword="null"/> when none.</summary>
    public HashSet<string>? CdataSectionElements { get; private set; }

    /// <summary>Gets the elements that are not indented, nor their descendants, as <c>Q{uri}local</c> keys; <see langword="null"/> when none.</summary>
    public HashSet<string>? SuppressIndentation { get; private set; }

    /// <summary>Gets a value indicating whether the canonical form is requested (<c>canonical</c>, Serialization 4.0); the default is no.</summary>
    public bool Canonical { get; private set; }

    /// <summary>Gets a value indicating whether the json method writes <c>/</c> as <c>\/</c> (<c>escape-solidus</c>); the default is yes.</summary>
    public bool EscapeSolidus { get; private set; } = true;

    /// <summary>Gets a value indicating whether the json method writes one JSON text per item (<c>json-lines</c>); the default is no.</summary>
    public bool JsonLines { get; private set; }

    /// <summary>Gets the string for one indentation level, already unescaped; <see langword="null"/> for the implementation default.</summary>
    public string? IndentUnit { get; private set; }

    /// <summary>Gets a value indicating whether attributes may go on separate lines when indenting (<c>indent-attributes</c>); the default is no.</summary>
    public bool IndentAttributes { get; private set; }

    /// <summary>Gets the string that replaces every line feed, already unescaped; <see langword="null"/> for the implementation default.</summary>
    public string? LineEnding { get; private set; }

    /// <summary>Gets the field separator of the csv method; the default is a comma.</summary>
    public char CsvSeparator { get; private set; } = ',';

    /// <summary>Gets the quote character of the csv method; the default is a double quote.</summary>
    public char CsvQuoteCharacter { get; private set; } = '"';

    /// <summary>Gets a value indicating whether the csv method writes the column names as the first row; the default is no.</summary>
    public bool CsvHeader { get; private set; }

    /// <summary>Builds the key of an element name in <see cref="CdataSectionElements"/> and <see cref="SuppressIndentation"/>.</summary>
    /// <param name="namespaceUri">The namespace URI, empty for none.</param>
    /// <param name="local">The local name.</param>
    /// <returns>The key.</returns>
    public static string NameKey(string namespaceUri, string local) => "Q{" + namespaceUri + "}" + local;

    /// <summary>Creates the parameters of a node that is serialized inside another output method: no declaration, no other parameter.</summary>
    /// <param name="method">The method.</param>
    /// <returns>The parameters.</returns>
    public static SerializationParameters ForNode(SerializationMethod method) => new() { Method = method };

    /// <summary>
    /// Creates the parameters of a node that the canonical json method serializes (Serialization 4.0): every parameter is inherited
    /// and only the method is the one of <see cref="JsonNodeOutputMethod"/>.
    /// </summary>
    /// <returns>The parameters.</returns>
    public SerializationParameters ForCanonicalNode()
    {
        var result = (SerializationParameters)MemberwiseClone();
        result.Method = JsonNodeOutputMethod;
        return result;
    }

    /// <summary>
    /// Creates the parameters of the markup that the canonical xhtml method hands to the canonicalization: of all parameters only
    /// <see cref="Html5"/>, <see cref="IncludeContentType"/>, <see cref="MediaType"/>, and the <see cref="NormalizationForm"/> remain (Serialization 4.0).
    /// </summary>
    /// <returns>The parameters.</returns>
    public SerializationParameters ForCanonicalMarkup() =>
        new()
        {
            Method = SerializationMethod.Xhtml,
            Canonical = true,
            Html5 = Html5,
            IncludeContentType = IncludeContentType,
            MediaType = MediaType,
            NormalizationForm = NormalizationForm,
            EscapeUriAttributes = false,
        };

    /// <summary>Reads the parameters argument.</summary>
    /// <param name="argument">The second argument: empty, a map, or an <c>output:serialization-parameters</c> element.</param>
    /// <returns>The parameters.</returns>
    /// <exception cref="XPathException">A parameter is invalid (SEPM0016), has the wrong type (XPTY0004), or names an unsupported method (SESU0013).</exception>
    public static SerializationParameters Read(in XdmSequence argument) => Read(in argument, SerializationProfile.V31);

    /// <summary>Reads the parameters argument under an edition of the serialization parameters.</summary>
    /// <param name="argument">The second argument: empty, a map, or an <c>output:serialization-parameters</c> element.</param>
    /// <param name="profile">The edition; under <see cref="SerializationProfile.V31"/> the parameters of version 4.0 are ignored.</param>
    /// <returns>The parameters.</returns>
    /// <exception cref="XPathException">A parameter is invalid (SEPM0016), has the wrong type (XPTY0004), or names an unsupported method (SESU0013).</exception>
    public static SerializationParameters Read(in XdmSequence argument, SerializationProfile profile)
    {
        var result = new SerializationParameters { _profile = profile };
        if (argument.IsEmpty)
        {
            return result;
        }

        if (XdmMap.TryRead(in argument, out var map))
        {
            foreach (var entry in map!.Entries())
            {
                if (entry.Key.TryGetString(out var key))
                {
                    result.ApplyEntry(key!, entry.Value);
                }
                else if (entry.Key.TryGetQName(out var name))
                {
                    // The name of an implementation-defined parameter: one in a namespace is ignored, and one without a namespace is
                    // not a name that is defined, which Serialization 4.0 rejects (option parameter conventions).
                    if (profile == SerializationProfile.V40 && string.IsNullOrEmpty(name!.Name.NamespaceName))
                    {
                        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                    }
                }
                else
                {
                    throw SerializeErrors.InvalidParameter();
                }
            }

            result.CheckCsvCharacters();
            return result;
        }

        // The type of the argument is map(*) or element(output:serialization-parameters).
        if (
            argument.Count == 1
            && argument[0].TryGetNode(out var root)
            && root.Kind == XdmNodeKind.Element
            && IsOutput(root, "serialization-parameters")
        )
        {
            result.ReadDocument(root);
            result.CheckCsvCharacters();
            return result;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static bool IsOutput(in XPathNode node, string? local) =>
        node.Tree!.Names.GetString(node.Name().NamespaceUri) == OutputNamespace
        && (local is null || node.Tree.Names.GetString(node.Name().Local) == local);

    private static bool? ParseBoolean(string raw) =>
        Token(raw) switch
        {
            "yes" or "true" or "1" => true,
            "no" or "false" or "0" => false,
            _ => null,
        };

    private SerializationMethod ParseMethod(string? value, bool nodeMethod) =>
        value switch
        {
            "xml" => SerializationMethod.Xml,
            "text" => SerializationMethod.Text,
            "xhtml" => SerializationMethod.Xhtml,
            "html" => SerializationMethod.Html,
            "json" when !nodeMethod => SerializationMethod.Json,
            "adaptive" when !nodeMethod => SerializationMethod.Adaptive,
            "csv" when !nodeMethod && _profile == SerializationProfile.V40 => SerializationMethod.Csv,
            null => throw SerializeErrors.InvalidParameter(),
            _ => throw SerializeErrors.UnsupportedMethod(),
        };

    private static readonly string[] NewParameters =
    [
        "canonical",
        "escape-solidus",
        "json-lines",
        "indent-unit",
        "indent-attributes",
        "line-ending",
        "csv-separator",
        "csv-quote-character",
        "csv-header",
    ];

    private bool IsNewParameter(string key) =>
        _profile == SerializationProfile.V40 && Array.IndexOf(NewParameters, key) >= 0;

    // indent-unit: only spaces or only tabs, a tab may be written \t (pattern (\t|\\t)*| *).
    private static string ParseIndentUnit(string raw)
    {
        if (raw.Trim(' ').Length == 0)
        {
            return raw;
        }

        var unit = new StringBuilder();
        for (var i = 0; i < raw.Length; i++)
        {
            if (raw[i] == (char)9)
            {
                _ = unit.Append((char)9);
            }
            else if (raw[i] == '\\' && i + 1 < raw.Length && raw[i + 1] == 't')
            {
                _ = unit.Append((char)9);
                i++;
            }
            else
            {
                throw SerializeErrors.InvalidParameter();
            }
        }

        return unit.ToString();
    }

    // line-ending: a line feed, a carriage return, or both, each possibly written as an escape (\n, \r).
    private static string ParseLineEnding(string raw) =>
        raw switch
        {
            "\n" or "\\n" => "\n",
            "\r" or "\\r" => "\r",
            "\r\n" or "\\r\\n" => "\r\n",
            _ => throw SerializeErrors.InvalidParameter(),
        };

    // csv-separator and csv-quote-character: exactly one character, not a line break.
    private static char ParseCsvCharacter(string raw) =>
        raw.Length == 1 && raw[0] is not ('\n' or '\r') ? raw[0] : throw SerializeErrors.InvalidParameter();

    // The separator and the quote character differ; checked once both are read, so the order of the entries does not matter.
    private void CheckCsvCharacters()
    {
        if (CsvSeparator == CsvQuoteCharacter)
        {
            throw SerializeErrors.InvalidParameter();
        }
    }

    // A parameter of the 4.0 edition read from a map; true when the key is one of them.
    private bool ApplyNewEntry(string key, in XdmSequence value)
    {
        if (!IsNewParameter(key))
        {
            return false;
        }

        if (value.Count == 0)
        {
            // Declared with "?": the empty sequence stands for the default.
            return true;
        }

        switch (key)
        {
            case "canonical":
                Canonical = Boolean(in value);
                break;
            case "escape-solidus":
                EscapeSolidus = Boolean(in value);
                break;
            case "json-lines":
                JsonLines = Boolean(in value);
                break;
            case "indent-unit":
                IndentUnit = ParseIndentUnit(String(in value));
                break;
            case "indent-attributes":
                IndentAttributes = Boolean(in value);
                break;
            case "line-ending":
                LineEnding = ParseLineEnding(String(in value));
                break;
            case "csv-separator":
                CsvSeparator = ParseCsvCharacter(String(in value));
                break;
            case "csv-quote-character":
                CsvQuoteCharacter = ParseCsvCharacter(String(in value));
                break;
            default:
                CsvHeader = Boolean(in value);
                break;
        }

        return true;
    }

    // A parameter of the 4.0 edition read from a parameter element; true when the name is one of them.
    private bool ApplyNewElement(string name, string raw)
    {
        if (!IsNewParameter(name))
        {
            return false;
        }

        switch (name)
        {
            case "canonical":
                Canonical = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "escape-solidus":
                EscapeSolidus = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "json-lines":
                JsonLines = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "indent-unit":
                IndentUnit = ParseIndentUnit(raw);
                break;
            case "indent-attributes":
                IndentAttributes = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "line-ending":
                LineEnding = ParseLineEnding(raw);
                break;
            case "csv-separator":
                CsvSeparator = ParseCsvCharacter(raw);
                break;
            case "csv-quote-character":
                CsvQuoteCharacter = ParseCsvCharacter(raw);
                break;
            default:
                CsvHeader = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
        }

        return true;
    }

    // The parameters of Serialization 3.1 that a parameter map or element can carry; the ones of version 4.0 are NewParameters.
    private static readonly string[] KnownParameters =
    [
        "allow-duplicate-names",
        "byte-order-mark",
        "cdata-section-elements",
        "doctype-public",
        "doctype-system",
        "encoding",
        "escape-uri-attributes",
        "html-version",
        "include-content-type",
        "indent",
        "item-separator",
        "json-node-output-method",
        "media-type",
        "method",
        "normalization-form",
        "omit-xml-declaration",
        "standalone",
        "suppress-indentation",
        "undeclare-prefixes",
        "use-character-maps",
        "version",
    ];

    // A parameter of a map: the value is a sequence that must have the type of the parameter, else XPTY0004. The value is converted like
    // the argument of a function: it is atomized (an array contributes its members), and an xs:untypedAtomic is cast to the type.
    private void ApplyEntry(string key, in XdmSequence argument)
    {
        if (!IsNewParameter(key) && Array.IndexOf(KnownParameters, key) < 0)
        {
            // An unknown name is ignored; Serialization 4.0 rejects it.
            if (_profile == SerializationProfile.V40)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            return;
        }

        var value = key == "use-character-maps" ? argument : XPathAtomization.Atomize(in argument);
        if (ApplyNewEntry(key, in value))
        {
            return;
        }

        // These parameters are declared with "?" (Functions and Operators 3.1, 14.8): the empty sequence stands for the default.
        if (
            value.Count == 0
            && key
                is "indent"
                    or "allow-duplicate-names"
                    or "item-separator"
                    or "json-node-output-method"
                    or "use-character-maps"
                    or "cdata-section-elements"
                    or "suppress-indentation"
                    or "version"
                    or "standalone"
                    or "doctype-public"
                    or "doctype-system"
                    or "encoding"
                    or "normalization-form"
                    or "byte-order-mark"
                    or "html-version"
                    or "include-content-type"
                    or "media-type"
                    or "escape-uri-attributes"
                    or "undeclare-prefixes"
        )
        {
            return;
        }

        switch (key)
        {
            case "method" when value.Count == 1:
                Method = ParseMethod(String(in value), nodeMethod: false);
                break;
            case "method":
                // Keeps the earlier behavior: a value that is not one item is ignored.
                break;
            case "json-node-output-method":
                JsonNodeOutputMethod = ParseMethod(String(in value), nodeMethod: true);
                break;
            case "omit-xml-declaration" when value.Count == 1:
                OmitDeclaration =
                    value[0].TryGetBoolean(out var omit) ? omit
                    : value[0].TryGetUntypedAtomic(out _) ? Boolean(in value)
                    : throw SerializeErrors.InvalidParameter();
                break;
            case "indent":
                Indent = Boolean(in value);
                break;
            case "allow-duplicate-names":
                AllowDuplicateNames = Boolean(in value);
                break;
            case "item-separator":
                ItemSeparator = String(in value);
                break;
            case "version":
                Version = String(in value);
                break;
            case "doctype-public":
                DoctypePublic = String(in value);
                break;
            case "doctype-system":
                DoctypeSystem = String(in value);
                break;
            case "standalone":
                // An xs:boolean (the empty sequence stands for omit). The strings of the element (yes, no, true, false, 1, 0, and omit) are accepted as an
                // extension; every other string is a type error.
                Standalone =
                    ExactlyOne(in value).TryGetString(out var standalone)
                    && standalone is "yes" or "no" or "true" or "false" or "1" or "0" or "omit"
                        ? ParseStandalone(standalone!)
                        : Boolean(in value);
                break;
            case "encoding":
                SetEncoding(String(in value));
                break;
            case "normalization-form":
                NormalizationForm = SerializationEncoding.ParseForm(String(in value));
                break;
            case "byte-order-mark":
                // The result of fn:serialize is a string, so the mark has no effect there; the file functions write it.
                ByteOrderMark = Boolean(in value);
                break;
            case "html-version":
                Html5 = HtmlVersion(in value);
                break;
            case "include-content-type":
                IncludeContentType = Boolean(in value);
                break;
            case "media-type":
                MediaType = String(in value);
                break;
            case "escape-uri-attributes":
                EscapeUriAttributes = Boolean(in value);
                break;
            case "undeclare-prefixes":
                UndeclarePrefixes = Boolean(in value);
                break;
            case "use-character-maps":
                ReadCharacterMap(in value);
                break;
            case "cdata-section-elements":
                CdataSectionElements = ReadNames(in value);
                break;
            case "suppress-indentation":
                SuppressIndentation = ReadNames(in value);
                break;
        }
    }

    // A sequence of xs:QName values.
    private static HashSet<string> ReadNames(in XdmSequence value)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < value.Count; i++)
        {
            _ = value[i].TryGetQName(out var name);
            _ = names.Add(
                name is null
                    ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
                    : NameKey(name.Name.NamespaceName ?? string.Empty, name.Name.LocalName)
            );
        }

        return names;
    }

    // The value of a parameter element: whitespace-separated EQNames or lexical QNames, the prefixes resolved on the element.
    private static HashSet<string> ReadNames(in XPathNode element, string raw)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in raw.Split([' ', (char)9, (char)10, (char)13], StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.StartsWith("Q{", StringComparison.Ordinal) && token.AsSpan().IndexOf('}') is var close and > 0)
            {
                _ = names.Add(NameKey(token.Substring(2, close - 2), token.Substring(close + 1)));
                continue;
            }

            var colon = token.AsSpan().IndexOf(':');
            var prefix = colon < 0 ? string.Empty : token.Substring(0, colon);
            if (colon < 0)
            {
                _ = names.Add(NameKey(string.Empty, token));
            }
            else if (InScopeNamespaces.TryResolve(in element, prefix.AsSpan(), out var uri))
            {
                _ = names.Add(NameKey(uri, token.Substring(colon + 1)));
            }
            else
            {
                throw SerializeErrors.InvalidParameter();
            }
        }

        return names;
    }

    // The html-version of a map: an xs:decimal (an xs:integer is one too); the versions from 5 on are HTML 5.
    private static bool HtmlVersion(in XdmSequence value)
    {
        var item = ExactlyOne(in value);
        if (item.TryGetInteger(out var integer))
        {
            return integer >= 5;
        }

        if (item.TryGetUntypedAtomic(out var lexical))
        {
            var parsed = XsdDecimal.Parse(lexical.AsSpan().Trim());
            return parsed.Success
                ? parsed.Value.CompareTo(new XsdDecimal(5, 0)) >= 0
                : throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
        }

        return item.TryGetDecimal(out var version)
            ? version.CompareTo(new XsdDecimal(5, 0)) >= 0
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // The html-version of a parameter element: the lexical form of an xs:decimal, else SEPM0016.
    private static bool ParseHtmlVersion(string raw)
    {
        var parsed = XsdDecimal.Parse(raw.AsSpan().Trim());
        return parsed.Success
            ? parsed.Value.CompareTo(new XsdDecimal(5, 0)) >= 0
            : throw SerializeErrors.InvalidParameter();
    }

    // The item of an atomized value: the strings, and the xs:untypedAtomic values that are cast to xs:string, are accepted.
    private static string AtomicString(in XdmItem item) =>
        item.TryGetString(out var text) ? text!
        : item.TryGetUntypedAtomic(out var lexical) ? lexical!
        : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static XdmItem ExactlyOne(in XdmSequence value) =>
        value.Count == 1 ? value[0] : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    private static string String(in XdmSequence value) => AtomicString(ExactlyOne(in value));

    // yes, no, or omit (the lexical forms of the boolean values are those of the other flags); omit leaves the pseudo-attribute out.
    private static bool? ParseStandalone(string raw) =>
        raw == "omit" ? null : ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();

    // An xs:boolean; an xs:untypedAtomic is cast to xs:boolean (true, false, 1, or 0), as the function conversion rules ask.
    private static bool Boolean(in XdmSequence value)
    {
        var item = ExactlyOne(in value);
        if (item.TryGetBoolean(out var result))
        {
            return result;
        }

        if (!item.TryGetUntypedAtomic(out var lexical))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return lexical!.Trim(' ', (char)9, (char)10, (char)13) switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => throw XPathErrors.Exception(XPathErrorCodes.FORG0001),
        };
    }

    private void SetEncoding(string name)
    {
        SerializationEncoding.Resolve(name, out var encoding);
        EncodingName = name.Trim();
        Encoding = encoding;
    }

    private void ReadCharacterMap(in XdmSequence value)
    {
        if (!XdmMap.TryRead(in value, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var characters = new CharacterMap();
        foreach (var entry in map!.Entries())
        {
            if (!entry.Key.TryGetString(out var character))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            // The value is an xs:string. The option parameter conventions of Serialization 4.0 convert a node (atomized) and an
            // xs:untypedAtomic (cast); the rules of 3.1 are not applied to the values of this map.
            var replacement =
                _profile == SerializationProfile.V40 ? String(XPathAtomization.Atomize(entry.Value))
                : ExactlyOne(entry.Value).TryGetString(out var text) ? text!
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            characters.Add(character!, replacement);
        }

        CharacterMap = characters;
    }

    // The document is checked against the schema of output:serialization-parameters (Functions and Operators 3.1, 14.8): a value that
    // does not conform is SEPM0017 here, not SEPM0016 as in a map. The errors of an unsupported method, encoding, or normalization form stay.
    private void ReadDocument(in XPathNode root)
    {
        try
        {
            CheckNoAttributes(in root);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var child = root.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
            {
                if (child.Kind == XdmNodeKind.Text)
                {
                    CheckWhitespace(in child);
                }
                else if (child.Kind == XdmNodeKind.Element)
                {
                    var uri = child.Tree!.Names.GetString(child.Name().NamespaceUri);
                    var local = child.Tree.Names.GetString(child.Name().Local);
                    if (uri.Length == 0)
                    {
                        // The element of a parameter is in the namespace of the serialization or in one of an implementation.
                        throw SerializeErrors.InvalidParameterDocument();
                    }

                    if (!seen.Add(NameKey(uri, local)))
                    {
                        throw SerializeErrors.DuplicateParameter();
                    }

                    if (uri == OutputNamespace)
                    {
                        ApplyElement(child, local);
                    }
                }
            }
        }
        catch (XPathException exception) when (exception.Diagnostic.QName == SerializeErrors.SEPM0016)
        {
            throw SerializeErrors.InvalidParameterDocument();
        }
    }

    // An element has no attribute; the attributes of the XML namespace (xml:lang and the like) are not checked.
    private static void CheckNoAttributes(in XPathNode element)
    {
        for (var attribute = element.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
        {
            if (element.Tree!.Names.GetString(attribute.Name().NamespaceUri) != XmlNamespace)
            {
                throw SerializeErrors.InvalidParameterDocument();
            }
        }
    }

    private static void CheckWhitespace(in XPathNode text)
    {
        foreach (var character in text.StringValue())
        {
            if (character is not (' ' or (char)9 or (char)10 or (char)13))
            {
                throw SerializeErrors.InvalidParameterDocument();
            }
        }
    }

    // The element of a parameter has no child, and no attribute but value, which has no namespace.
    private static string ValueOf(in XPathNode element)
    {
        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            if (child.Kind == XdmNodeKind.Element)
            {
                throw SerializeErrors.InvalidParameterDocument();
            }

            if (child.Kind == XdmNodeKind.Text)
            {
                CheckWhitespace(in child);
            }
        }

        string? value = null;
        for (var attribute = element.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
        {
            var names = element.Tree!.Names;
            if (
                names.GetString(attribute.Name().NamespaceUri).Length == 0
                && names.GetString(attribute.Name().Local) == "value"
            )
            {
                value = attribute.StringValue();
            }
            else if (names.GetString(attribute.Name().NamespaceUri) != XmlNamespace)
            {
                throw SerializeErrors.InvalidParameterDocument();
            }
        }

        return value ?? throw SerializeErrors.InvalidParameterDocument();
    }

    // The value of an enumeration, a boolean, or a number: the whitespace around it is not significant (xs:token).
    private static string Token(string raw) => raw.Trim(' ', (char)9, (char)10, (char)13);

    // A parameter element: <output:name value="..."/>, or for use-character-maps the character-map children.
    private void ApplyElement(in XPathNode child, string name)
    {
        if (name == "use-character-maps")
        {
            ReadCharacterMapElement(child);
            return;
        }

        if (IsNewParameter(name))
        {
            _ = ApplyNewElement(name, ValueOf(in child));
            return;
        }

        if (Array.IndexOf(NewParameters, name) >= 0)
        {
            // A parameter of version 4.0 under the edition 3.1: it is read and ignored, as it always was.
            return;
        }

        if (Array.IndexOf(KnownParameters, name) < 0)
        {
            throw SerializeErrors.InvalidParameterDocument();
        }

        var raw = ValueOf(in child);
        switch (name)
        {
            case "method":
                Method = ParseMethod(Token(raw), nodeMethod: false);
                break;
            case "json-node-output-method":
                JsonNodeOutputMethod = ParseMethod(Token(raw), nodeMethod: true);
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
            case "version":
                Version = raw;
                break;
            case "standalone":
                Standalone = ParseStandalone(Token(raw));
                break;
            case "doctype-public":
                DoctypePublic = raw;
                break;
            case "encoding":
                SetEncoding(raw);
                break;
            case "normalization-form":
                NormalizationForm = SerializationEncoding.ParseForm(raw);
                break;
            case "byte-order-mark":
                ByteOrderMark = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "doctype-system":
                DoctypeSystem = raw;
                break;
            case "html-version":
                Html5 = ParseHtmlVersion(raw);
                break;
            case "include-content-type":
                IncludeContentType = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "media-type":
                MediaType = raw;
                break;
            case "escape-uri-attributes":
                EscapeUriAttributes = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "undeclare-prefixes":
                UndeclarePrefixes = ParseBoolean(raw) ?? throw SerializeErrors.InvalidParameter();
                break;
            case "cdata-section-elements":
                CdataSectionElements = ReadNames(in child, raw);
                break;
            case "suppress-indentation":
                SuppressIndentation = ReadNames(in child, raw);
                break;
        }
    }

    // use-character-maps: no attribute, and character-map children, each with the attributes character (one code point) and
    // map-string, and nothing else; one character is mapped once (SEPM0018).
    private void ReadCharacterMapElement(in XPathNode element)
    {
        CheckNoAttributes(in element);
        var characters = new CharacterMap();
        var mapped = new HashSet<string>(StringComparer.Ordinal);
        for (var entry = element.FirstChild(); !entry.IsEmpty(); entry = entry.NextSibling())
        {
            if (entry.Kind == XdmNodeKind.Text)
            {
                CheckWhitespace(in entry);
                continue;
            }

            if (entry.Kind != XdmNodeKind.Element)
            {
                continue;
            }

            if (!IsOutput(entry, "character-map"))
            {
                throw SerializeErrors.InvalidParameterDocument();
            }

            for (var content = entry.FirstChild(); !content.IsEmpty(); content = content.NextSibling())
            {
                if (content.Kind == XdmNodeKind.Element)
                {
                    throw SerializeErrors.InvalidParameterDocument();
                }

                if (content.Kind == XdmNodeKind.Text)
                {
                    CheckWhitespace(in content);
                }
            }

            string? character = null;
            string? replacement = null;
            var names = entry.Tree!.Names;
            for (var attribute = entry.FirstAttribute(); !attribute.IsEmpty(); attribute = attribute.NextAttribute())
            {
                var attributeName = names.GetString(attribute.Name().Local);
                if (names.GetString(attribute.Name().NamespaceUri).Length == 0 && attributeName == "character")
                {
                    character = attribute.StringValue();
                }
                else if (names.GetString(attribute.Name().NamespaceUri).Length == 0 && attributeName == "map-string")
                {
                    replacement = attribute.StringValue();
                }
                else if (names.GetString(attribute.Name().NamespaceUri) != XmlNamespace)
                {
                    throw SerializeErrors.InvalidParameterDocument();
                }
            }

            if (character is null || replacement is null || !IsOneCodePoint(character))
            {
                throw SerializeErrors.InvalidParameterDocument();
            }

            if (!mapped.Add(character))
            {
                throw SerializeErrors.DuplicateCharacterMapping();
            }

            characters.Add(character, replacement);
        }

        CharacterMap = characters;
    }

    private static bool IsOneCodePoint(string character) =>
        character.Length == 1
        || (character.Length == 2 && char.IsHighSurrogate(character[0]) && char.IsLowSurrogate(character[1]));
}
