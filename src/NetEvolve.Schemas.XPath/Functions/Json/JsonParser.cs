namespace NetEvolve.Schemas.XPath.Functions.Json;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A recursive-descent JSON parser (RFC 7159) over a string that builds the XDM value of <c>fn:parse-json</c> (Functions and Operators
/// 3.1, 17.4.1): an object is a map, an array is an array, a string is <c>xs:string</c>, a number is <c>xs:double</c>, <see langword="true"/> and
/// <see langword="false"/> are <c>xs:boolean</c>, and <see langword="null"/> is the empty sequence.
/// </summary>
/// <remarks>
/// Limitations: a number is always an <c>xs:double</c>. With <c>escape</c> every escape sequence stays as written, and the fallback is not
/// used. The liberal mode accepts trailing commas, raw control characters in strings, unknown escape sequences (the character after the
/// backslash), and leading zeros. The nesting depth is bounded by the recursion limit of the evaluation context.
/// </remarks>
internal ref struct JsonParser
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private readonly string _text;
    private readonly JsonOptions _options;
    private readonly XPathEvaluationContext _context;
    private readonly StringBuilder? _xml;
    private int _position;
    private string? _key;
    private bool _keyEscaped;

    private JsonParser(string text, in JsonOptions options, XPathEvaluationContext context, StringBuilder? xml)
    {
        _text = text;
        _options = options;
        _context = context;
        _xml = xml;
        _position = 0;
        _key = null;
        _keyEscaped = false;
    }

    /// <summary>Parses a JSON text.</summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="options">The options.</param>
    /// <param name="context">The evaluation context: it holds the recursion limit and runs the fallback function.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The text is no JSON (FOJS0001), or repeats a key under <c>reject</c> (FOJS0003).</exception>
    internal static XdmSequence Parse(string text, in JsonOptions options, XPathEvaluationContext context)
    {
        var parser = new JsonParser(text, in options, context, null);
        parser.SkipByteOrderMark();
        var value = parser.ParseValue(1);
        parser.SkipWhitespace();
        return parser._position == text.Length ? value : throw Syntax();
    }

    /// <summary>Parses a JSON text into the XML representation of JSON of <c>fn:json-to-xml</c> (Functions and Operators 3.1, 17.1.1).</summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="options">The options.</param>
    /// <param name="context">The evaluation context: it holds the recursion limit and runs the fallback function.</param>
    /// <returns>The XML text of the root element, in the namespace of the functions.</returns>
    /// <exception cref="XPathException">The text is no JSON (FOJS0001), or repeats a key under <c>reject</c> (FOJS0003).</exception>
    internal static string ParseToXml(string text, in JsonOptions options, XPathEvaluationContext context)
    {
        var xml = new StringBuilder();
        var parser = new JsonParser(text, in options, context, xml);
        parser.SkipByteOrderMark();
        _ = parser.ParseValue(1);
        parser.SkipWhitespace();
        return parser._position == text.Length ? xml.ToString() : throw Syntax();
    }

    // XPath 4.0: a byte order mark at the start of the text is skipped.
    private void SkipByteOrderMark()
    {
        if (_options.V40 && _text.Length > 0 && _text[0] == '\uFEFF')
        {
            _position = 1;
        }
    }

    // The opening tag of an element of the XML representation: the name, the namespace on the root, and the pending key.
    private void Open(string name, bool escaped = false)
    {
        var xml = _xml!;
        var root = xml.Length == 0;
        _ = xml.Append('<').Append(name);
        if (root)
        {
            _ = xml.Append(" xmlns=\"").Append(JsonXml.Namespace).Append('"');
        }

        if (_key is not null)
        {
            _ = xml.Append(" key=\"");
            JsonXml.Escape(xml, _key, attribute: true);
            _ = xml.Append('"');
            if (_keyEscaped)
            {
                _ = xml.Append(" escaped-key=\"true\"");
            }

            _key = null;
            _keyEscaped = false;
        }

        if (escaped)
        {
            _ = xml.Append(" escaped=\"true\"");
        }
    }

    private XdmSequence Leaf(string name, string? content, XdmSequence value)
    {
        if (_xml is not { } xml)
        {
            return value;
        }

        Open(name);
        if (content is null)
        {
            _ = xml.Append("/>");
        }
        else
        {
            _ = xml.Append('>');
            JsonXml.Escape(xml, content, attribute: false);
            _ = xml.Append("</").Append(name).Append('>');
        }

        return XdmSequence.Empty;
    }

    private static XPathException Syntax() => XPathErrors.Exception(XPathErrorCodes.FOJS0001);

    private XdmSequence ParseValue(int depth)
    {
        _context.Limits.ThrowIfTooDeep(depth, NoLocation);
        SkipWhitespace();
        if (_position >= _text.Length)
        {
            throw Syntax();
        }

        var c = _text[_position];
        switch (c)
        {
            case '{':
                return ParseObject(depth);
            case '[':
                return ParseArray(depth);
            case '"':
            {
                var text = ParseString();
                if (_xml is not { } xml)
                {
                    return XdmSequence.Create(XdmItem.FromString(text));
                }

                Open("string", _options.Escape && text.AsSpan().IndexOf('\\') >= 0);
                _ = xml.Append('>');
                JsonXml.Escape(xml, text, attribute: false);
                _ = xml.Append("</string>");
                return XdmSequence.Empty;
            }
            case 't':
                Expect("true");
                return Leaf("boolean", "true", XdmSequence.Create(XdmItem.FromBoolean(true)));
            case 'f':
                Expect("false");
                return Leaf("boolean", "false", XdmSequence.Create(XdmItem.FromBoolean(false)));
            case 'n':
                Expect("null");
                return Leaf("null", null, _options.V40 ? _options.NullValue : XdmSequence.Empty);
            default:
                return ParseNumber();
        }
    }

    private void Expect(string literal)
    {
        if (string.CompareOrdinal(_text, _position, literal, 0, literal.Length) != 0)
        {
            throw Syntax();
        }

        _position += literal.Length;
    }

    private XdmSequence ParseObject(int depth)
    {
        _position++;
        var map = XdmMap.Empty;
        HashSet<string>? seen = null;
        if (_xml is not null)
        {
            Open("map");
            _ = _xml.Append('>');
            seen = [];
        }

        SkipWhitespace();
        if (Peek() == '}')
        {
            _position++;
            return EndObject(map);
        }

        while (true)
        {
            SkipWhitespace();
            if (_options.Liberal && Peek() == '}')
            {
                _position++;
                return EndObject(map);
            }

            if (Peek() != '"')
            {
                throw Syntax();
            }

            var keyText = ParseString();
            var key = XdmItem.FromString(keyText);
            SkipWhitespace();
            if (Peek() != ':')
            {
                throw Syntax();
            }

            _position++;
            var duplicate = seen is null ? map.TryGetEntry(key, out _) : !seen.Add(keyText);
            var mark = _xml?.Length ?? 0;
            _key = seen is null ? null : keyText;
            _keyEscaped = _options.Escape && keyText.AsSpan().IndexOf('\\') >= 0;
            var value = ParseValue(depth + 1);
            if (!duplicate)
            {
                if (seen is null)
                {
                    map = map.Put(key, value);
                }
            }
            else if (_options.Duplicates == JsonDuplicates.Reject)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0003);
            }
            else if (seen is null)
            {
                if (_options.Duplicates == JsonDuplicates.UseLast)
                {
                    map = map.Put(key, value);
                }
            }
            else if (_options.Duplicates == JsonDuplicates.UseFirst)
            {
                _xml!.Length = mark;
            }

            SkipWhitespace();
            var next = Peek();
            _position++;
            if (next == '}')
            {
                return EndObject(map);
            }

            if (next != ',')
            {
                throw Syntax();
            }
        }
    }

    private XdmSequence EndObject(XdmMap map)
    {
        if (_xml is null)
        {
            return map.ToSequence();
        }

        _ = _xml.Append("</map>");
        return XdmSequence.Empty;
    }

    private XdmSequence ParseArray(int depth)
    {
        _position++;
        var members = new List<XdmSequence>();
        if (_xml is not null)
        {
            Open("array");
            _ = _xml.Append('>');
        }

        SkipWhitespace();
        if (Peek() == ']')
        {
            _position++;
            return EndArray(members);
        }

        while (true)
        {
            SkipWhitespace();
            if (_options.Liberal && Peek() == ']')
            {
                _position++;
                break;
            }

            members.Add(ParseValue(depth + 1));
            SkipWhitespace();
            var next = Peek();
            _position++;
            if (next == ']')
            {
                break;
            }

            if (next != ',')
            {
                throw Syntax();
            }
        }

        return EndArray(members);
    }

    private XdmSequence EndArray(List<XdmSequence> members)
    {
        if (_xml is null)
        {
            return XdmSequence.Create(XdmArray.Create([.. members]).ToItem());
        }

        _ = _xml.Append("</array>");
        return XdmSequence.Empty;
    }

    private XdmSequence ParseNumber()
    {
        var start = _position;
        if (Peek() == '-')
        {
            _position++;
        }

        var digitsStart = _position;
        SkipDigits();
        var integerDigits = _position - digitsStart;
        if (integerDigits == 0 || (!_options.Liberal && integerDigits > 1 && _text[digitsStart] == '0'))
        {
            throw Syntax();
        }

        if (Peek() == '.')
        {
            _position++;
            RequireDigits();
        }

        if (Peek() is 'e' or 'E')
        {
            _position++;
            if (Peek() is '+' or '-')
            {
                _position++;
            }

            RequireDigits();
        }

        var literal = _text.AsSpan(start, _position - start);
        if (_options.V40 && _xml is not null)
        {
            return Leaf("number", NumberContent(literal.ToString()), XdmSequence.Empty);
        }

        if (_options.V40 && _xml is null && _options.NumberFormat != JsonNumberFormat.Double)
        {
            return XdmSequence.Create(NumberOf(literal.ToString()));
        }

        // The literal is valid JSON, so it parses; an overflow gives the infinity of its sign.
        var value = XsdFloatingPoint.ParseDouble(literal, XsdVersion.V10).Value;

        return Leaf(
            "number",
            _xml is null ? null : NumberText.FormatFloating(value, single: false),
            XdmSequence.Create(XdmItem.FromDouble(value))
        );
    }

    // The number-format option of XPath 4.0: a literal without an exponent is a decimal (an integer when it has no fractional part) for
    // the formats decimal and adaptive; with an exponent it is a double for adaptive, and the decimal of that double for decimal.
    private XdmItem NumberOf(string literal)
    {
        var table = CastingCatalog.Default.Table;
        var hasExponent = literal.AsSpan().IndexOfAny('e', 'E') >= 0;
        if (hasExponent && _options.NumberFormat == JsonNumberFormat.Adaptive)
        {
            return XdmItem.FromDouble(XsdFloatingPoint.ParseDouble(literal, XsdVersion.V10).Value);
        }

        var source = XdmItem.FromString(literal);
        if (hasExponent)
        {
            var scientific = XdmItem.FromDouble(XsdFloatingPoint.ParseDouble(literal, XsdVersion.V10).Value);
            var status = table.TryCast(in scientific, XdmTypeId.XsDecimal, out source);
            if (status != CastStatus.Ok)
            {
                throw XPathErrors.Exception(status.ToErrorCode());
            }
        }

        var decimalStatus = table.TryCast(in source, XdmTypeId.XsDecimal, out var number);
        if (decimalStatus != CastStatus.Ok)
        {
            throw XPathErrors.Exception(decimalStatus.ToErrorCode());
        }

        // The canonical form of a decimal has a decimal point only when there is a fractional part.
        var canonical =
            table.TryCast(in number, XdmTypeId.XsString, out var text) == CastStatus.Ok
            && text.TryGetString(out var canonicalText)
            && canonicalText!.IndexOf('.', StringComparison.Ordinal) < 0
                ? canonicalText
                : null;
        if (canonical is not null)
        {
            var integerSource = XdmItem.FromString(canonical);
            if (table.TryCast(in integerSource, XdmTypeId.XsInteger, out var integer) == CastStatus.Ok)
            {
                return integer;
            }
        }

        return number;
    }

    // XPath 4.0: the number element keeps the lexical form of the input, or the string value of what the number-parser function returns for it.
    private string NumberContent(string literal)
    {
        if (_options.NumberParser is not { } function)
        {
            return literal;
        }

        var result = function.Invoke(_context, [XdmSequence.Create(XdmItem.FromUntypedAtomic(literal))]);
        return result.Count switch
        {
            0 => string.Empty,
            1 when !result[0].TryGetNode(out _) && result[0].Kind != XdmItemKind.Function => StringFunction.OfAtomic(
                result[0]
            ),
            _ => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
        };
    }

    private void RequireDigits()
    {
        var before = _position;
        SkipDigits();
        if (_position == before)
        {
            throw Syntax();
        }
    }

    private void SkipDigits()
    {
        while (_position < _text.Length && _text[_position] is >= '0' and <= '9')
        {
            _position++;
        }
    }

    private string ParseString()
    {
        _position++;
        var builder = new StringBuilder();
        while (true)
        {
            if (_position >= _text.Length)
            {
                throw Syntax();
            }

            var c = _text[_position++];
            if (c == '"')
            {
                return builder.ToString();
            }

            if (c == '\\')
            {
                ParseEscape(builder);
            }
            else if (c < ' ' && !_options.Liberal)
            {
                throw Syntax();
            }
            else if (_options.V40)
            {
                AppendRaw(builder, c);
            }
            else
            {
                _ = builder.Append(c);
            }
        }
    }

    private void ParseEscape(StringBuilder builder)
    {
        if (_position >= _text.Length)
        {
            throw Syntax();
        }

        var start = _position - 1;
        var e = _text[_position++];
        if (_options.V40)
        {
            ParseEscape40(builder, start, e);
            return;
        }

        if (e == 'u')
        {
            ParseUnicodeEscape(builder, start);
            return;
        }

        var decoded = e switch
        {
            '"' or '\\' or '/' => e,
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            _ => _options.Liberal ? e : throw Syntax(),
        };
        _ = _options.Escape ? builder.Append('\\').Append(e) : builder.Append(decoded);
    }

    // XPath 4.0: the escape sequence is resolved to a code point first; the permitted characters and the escape option then decide the form.
    private void ParseEscape40(StringBuilder builder, int start, char e)
    {
        int codePoint;
        if (e == 'u')
        {
            codePoint = ReadHex4();
            if (
                char.IsHighSurrogate((char)codePoint)
                && _position + 1 < _text.Length
                && _text[_position] == '\\'
                && _text[_position + 1] == 'u'
                && TryPeekHex4(_position + 2, out var low)
                && char.IsLowSurrogate((char)low)
            )
            {
                _position += 6;
                codePoint = char.ConvertToUtf32((char)codePoint, (char)low);
            }
        }
        else
        {
            codePoint = e switch
            {
                '"' or '\\' or '/' => e,
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => _options.Liberal ? e : throw Syntax(),
            };
        }

        Append40(builder, codePoint, _text.Substring(start, _position - start));
    }

    private void AppendRaw(StringBuilder builder, char c)
    {
        var codePoint = c;
        var written = string.Empty;
        if (char.IsHighSurrogate(c) && _position < _text.Length && char.IsLowSurrogate(_text[_position]))
        {
            _ = builder.Append(c).Append(_text[_position++]);
            return;
        }

        if (char.IsSurrogate(c) || c is '\uFFFE' or '\uFFFF' || c == '\0')
        {
            written = "\\u" + ((int)codePoint).ToString("X4", CultureInfo.InvariantCulture);
        }

        Append40(builder, codePoint, written);
    }

    private void Append40(StringBuilder builder, int codePoint, string written)
    {
        if (codePoint == 0 || codePoint is >= 0xD800 and <= 0xDFFF or 0xFFFE or 0xFFFF)
        {
            _ = _options.Escape ? builder.Append(EscapeForm(codePoint)) : builder.Append(Fallback(written));
            return;
        }

        if (_options.Escape && (codePoint < 0x20 || codePoint is >= 0x7F and <= 0x9F || codePoint == '\\'))
        {
            _ = builder.Append(EscapeForm(codePoint));
            return;
        }

        _ = codePoint < 0x10000 ? builder.Append((char)codePoint) : builder.Append(char.ConvertFromUtf32(codePoint));
    }

    // The two-character escape sequence where one exists, the six-character one with upper-case digits otherwise.
    private static string EscapeForm(int codePoint) =>
        codePoint switch
        {
            '\\' => "\\\\",
            '\b' => "\\b",
            '\f' => "\\f",
            '\n' => "\\n",
            '\r' => "\\r",
            '\t' => "\\t",
            _ => "\\u" + codePoint.ToString("X4", CultureInfo.InvariantCulture),
        };

    private void ParseUnicodeEscape(StringBuilder builder, int start)
    {
        var unit = ReadHex4();
        var valid = true;
        if (char.IsHighSurrogate((char)unit))
        {
            if (
                _position + 1 < _text.Length
                && _text[_position] == '\\'
                && _text[_position + 1] == 'u'
                && TryPeekHex4(_position + 2, out var low)
                && char.IsLowSurrogate((char)low)
            )
            {
                _position += 6;
                _ = _options.Escape
                    ? builder.Append(_text, start, _position - start)
                    : builder.Append((char)unit).Append((char)low);
                return;
            }

            valid = false;
        }
        else if (unit == 0 || char.IsLowSurrogate((char)unit))
        {
            valid = false;
        }

        if (valid)
        {
            _ = _options.Escape ? builder.Append(_text, start, _position - start) : builder.Append((char)unit);
            return;
        }

        var written = _text.Substring(start, _position - start);
        _ = builder.Append(_options.Escape ? written : Fallback(written));
    }

    private string Fallback(string escape)
    {
        if (_options.Fallback is not { } function)
        {
            return "�";
        }

        var result = function.Invoke(_context, [XdmSequence.Create(XdmItem.FromString(escape))]);
        if (_options.V40)
        {
            // XPath 4.0: the result is an atomic item, and its string value goes into the result.
            return result.Count == 1 && !result[0].TryGetNode(out _) && result[0].Kind != XdmItemKind.Function
                ? StringFunction.OfAtomic(result[0])
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return result.Count == 1 && result[0].TryGetString(out var text)
            ? text!
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private int ReadHex4()
    {
        if (!TryPeekHex4(_position, out var value))
        {
            throw Syntax();
        }

        _position += 4;
        return value;
    }

    private readonly bool TryPeekHex4(int at, out int value)
    {
        value = 0;
        if (at + 4 > _text.Length)
        {
            return false;
        }

        for (var i = 0; i < 4; i++)
        {
            var digit = _text[at + i] switch
            {
                >= '0' and <= '9' and var d => d - '0',
                >= 'a' and <= 'f' and var d => d - 'a' + 10,
                >= 'A' and <= 'F' and var d => d - 'A' + 10,
                _ => -1,
            };
            if (digit < 0)
            {
                return false;
            }

            value = (value << 4) | digit;
        }

        return true;
    }

    private readonly char Peek() => _position < _text.Length ? _text[_position] : '\0';

    private void SkipWhitespace()
    {
        while (_position < _text.Length && _text[_position] is ' ' or '\t' or '\n' or '\r')
        {
            _position++;
        }
    }
}
