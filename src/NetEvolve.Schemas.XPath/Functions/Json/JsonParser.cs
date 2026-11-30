namespace NetEvolve.Schemas.XPath.Functions.Json;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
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
    private int _position;

    private JsonParser(string text, in JsonOptions options, XPathEvaluationContext context)
    {
        _text = text;
        _options = options;
        _context = context;
        _position = 0;
    }

    /// <summary>Parses a JSON text.</summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="options">The options.</param>
    /// <param name="context">The evaluation context: it holds the recursion limit and runs the fallback function.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The text is no JSON (FOJS0001), or repeats a key under <c>reject</c> (FOJS0003).</exception>
    internal static XdmSequence Parse(string text, in JsonOptions options, XPathEvaluationContext context)
    {
        var parser = new JsonParser(text, in options, context);
        var value = parser.ParseValue(1);
        parser.SkipWhitespace();
        return parser._position == text.Length ? value : throw Syntax();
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
                return XdmSequence.Create(XdmItem.FromString(ParseString()));
            case 't':
                Expect("true");
                return XdmSequence.Create(XdmItem.FromBoolean(true));
            case 'f':
                Expect("false");
                return XdmSequence.Create(XdmItem.FromBoolean(false));
            case 'n':
                Expect("null");
                return XdmSequence.Empty;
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
        SkipWhitespace();
        if (Peek() == '}')
        {
            _position++;
            return map.ToSequence();
        }

        while (true)
        {
            SkipWhitespace();
            if (_options.Liberal && Peek() == '}')
            {
                _position++;
                return map.ToSequence();
            }

            if (Peek() != '"')
            {
                throw Syntax();
            }

            var key = XdmItem.FromString(ParseString());
            SkipWhitespace();
            if (Peek() != ':')
            {
                throw Syntax();
            }

            _position++;
            var value = ParseValue(depth + 1);
            if (!map.TryGetEntry(key, out _))
            {
                map = map.Put(key, value);
            }
            else if (_options.Duplicates == JsonDuplicates.Reject)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0003);
            }
            else if (_options.Duplicates == JsonDuplicates.UseLast)
            {
                map = map.Put(key, value);
            }

            SkipWhitespace();
            var next = Peek();
            _position++;
            if (next == '}')
            {
                return map.ToSequence();
            }

            if (next != ',')
            {
                throw Syntax();
            }
        }
    }

    private XdmSequence ParseArray(int depth)
    {
        _position++;
        var members = new List<XdmSequence>();
        SkipWhitespace();
        if (Peek() == ']')
        {
            _position++;
            return XdmSequence.Create(XdmArray.Empty.ToItem());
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

        return XdmSequence.Create(XdmArray.Create([.. members]).ToItem());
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

        var literal = _text.Substring(start, _position - start);
        if (!double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            // The literal is valid JSON, so a failure is an overflow on the runtimes that report it.
            value = literal[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
        }

        return XdmSequence.Create(XdmItem.FromDouble(value));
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
