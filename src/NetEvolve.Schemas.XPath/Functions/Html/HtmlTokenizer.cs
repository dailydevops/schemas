namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary>
/// The tokenizer of the HTML parsing algorithm (WHATWG HTML, 13.2.5), pulled by the tree construction. It works over the decoded text, with
/// the newlines normalized, and records every parse error that the specification names.
/// </summary>
/// <remarks>
/// The script data escape states (13.2.5.4 and following) are folded into <see cref="FindScriptEnd"/>: a <c>&lt;!--</c> escapes the script
/// text and a <c>&lt;script</c> inside it double-escapes it, so that a <c>&lt;/script</c> there does not end the element.
/// </remarks>
internal sealed class HtmlTokenizer
{
    // The named character references that a browser decodes without the semicolon (13.5).
    private static readonly string[] Legacy =
    [
        "AElig",
        "AMP",
        "Aacute",
        "Acirc",
        "Agrave",
        "Aring",
        "Atilde",
        "Auml",
        "COPY",
        "Ccedil",
        "ETH",
        "Eacute",
        "Ecirc",
        "Egrave",
        "Euml",
        "GT",
        "Iacute",
        "Icirc",
        "Igrave",
        "Iuml",
        "LT",
        "Ntilde",
        "Oacute",
        "Ocirc",
        "Ograve",
        "Oslash",
        "Otilde",
        "Ouml",
        "QUOT",
        "REG",
        "THORN",
        "Uacute",
        "Ucirc",
        "Ugrave",
        "Uuml",
        "Yacute",
        "aacute",
        "acirc",
        "acute",
        "aelig",
        "agrave",
        "amp",
        "aring",
        "atilde",
        "auml",
        "brvbar",
        "ccedil",
        "cedil",
        "cent",
        "copy",
        "curren",
        "deg",
        "divide",
        "eacute",
        "ecirc",
        "egrave",
        "eth",
        "euml",
        "frac12",
        "frac14",
        "frac34",
        "gt",
        "iacute",
        "icirc",
        "iexcl",
        "igrave",
        "iquest",
        "iuml",
        "laquo",
        "lt",
        "macr",
        "micro",
        "middot",
        "nbsp",
        "not",
        "ntilde",
        "oacute",
        "ocirc",
        "ograve",
        "ordf",
        "ordm",
        "oslash",
        "otilde",
        "ouml",
        "para",
        "plusmn",
        "pound",
        "quot",
        "raquo",
        "reg",
        "sect",
        "shy",
        "sup1",
        "sup2",
        "sup3",
        "szlig",
        "thorn",
        "times",
        "uacute",
        "ucirc",
        "ugrave",
        "uml",
        "uuml",
        "yacute",
        "yen",
        "yuml",
    ];

    private const int LongestLegacy = 6;
    private const int LongestName = 40;

    private readonly string _input;
    private readonly HtmlParseErrors _errors;
    private int _position;
    private string _lastStartTag = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="HtmlTokenizer"/> class.</summary>
    /// <param name="input">The decoded text.</param>
    /// <param name="errors">The collector of the parse errors.</param>
    internal HtmlTokenizer(string input, HtmlParseErrors errors)
    {
        _input = Normalize(input);
        _errors = errors;
    }

    /// <summary>Gets or sets the state, which the tree construction sets after a start tag that switches it.</summary>
    internal HtmlTokenizerState State { get; set; }

    /// <summary>Gets or sets a value indicating whether a CDATA section is allowed, which is so in foreign content.</summary>
    internal bool AllowCData { get; set; }

    /// <summary>Gets the position of the tokenizer in the normalized input.</summary>
    internal int Position => _position;

    /// <summary>Reads the next token.</summary>
    /// <returns>The token.</returns>
    internal HtmlToken Next()
    {
        while (true)
        {
            if (_position >= _input.Length)
            {
                return new HtmlToken(HtmlTokenKind.EndOfFile);
            }

            HtmlToken? token;
            switch (State)
            {
                case HtmlTokenizerState.RcData:
                case HtmlTokenizerState.RawText:
                case HtmlTokenizerState.ScriptData:
                    token = ReadRaw(State == HtmlTokenizerState.RcData);
                    break;
                case HtmlTokenizerState.Plaintext:
                    token = ReadPlaintext();
                    break;
                case HtmlTokenizerState.Data:
                default:
                    token = ReadData();
                    break;
            }

            if (token is not null)
            {
                if (token.Kind == HtmlTokenKind.StartTag)
                {
                    _lastStartTag = token.Data;
                }

                return token;
            }
        }
    }

    // CR LF and a lone CR become LF (13.2.3.5).
    private static string Normalize(string input)
    {
        if (input.AsSpan().IndexOf('\r') < 0)
        {
            return input;
        }

        var text = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] == '\r')
            {
                _ = text.Append('\n');
                if (i + 1 < input.Length && input[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                _ = text.Append(input[i]);
            }
        }

        return text.ToString();
    }

    private static HtmlToken Characters(string data) => new(HtmlTokenKind.Character) { Data = data };

    private static int DigitValue(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\f';

    private static bool IsAlpha(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private static bool IsAlphanumeric(char c) => IsAlpha(c) || c is >= '0' and <= '9';

    private static string Lower(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            chars[i] =
                c is >= 'A' and <= 'Z' ? (char)(c + 32)
                : c == '\0' ? '\uFFFD'
                : c;
        }

        return new string(chars);
    }

    private int IndexOfChar(char c, int from)
    {
        var index = _input.AsSpan(from).IndexOf(c);
        return index < 0 ? -1 : from + index;
    }

    private bool Matches(int at, string text, bool ignoreCase) =>
        at + text.Length <= _input.Length
        && string.Compare(
            _input,
            at,
            text,
            0,
            text.Length,
            ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal
        ) == 0;

    private HtmlToken? ReadData()
    {
        if (_input[_position] != '<')
        {
            var text = new StringBuilder();
            while (_position < _input.Length && _input[_position] != '<')
            {
                if (_input[_position] == '&')
                {
                    ReadCharacterReference(text, attribute: false);
                }
                else
                {
                    _ = text.Append(_input[_position++]);
                }
            }

            return Characters(text.ToString());
        }

        return ReadTagOpen();
    }

    private HtmlToken? ReadTagOpen()
    {
        if (_position + 1 >= _input.Length)
        {
            _errors.Report("eof-before-tag-name");
            _position++;
            return Characters("<");
        }

        var next = _input[_position + 1];
        if (next == '!')
        {
            return ReadMarkupDeclaration();
        }

        if (next == '/')
        {
            return ReadEndTagOpen();
        }

        if (IsAlpha(next))
        {
            _position++;
            return ReadTag(end: false);
        }

        if (next == '?')
        {
            _errors.Report("unexpected-question-mark-instead-of-tag-name");
            _position++;
            return ReadBogusComment();
        }

        _errors.Report("invalid-first-character-of-tag-name");
        _position++;
        return Characters("<");
    }

    private HtmlToken? ReadEndTagOpen()
    {
        if (_position + 2 >= _input.Length)
        {
            _errors.Report("eof-before-tag-name");
            _position += 2;
            return Characters("</");
        }

        var next = _input[_position + 2];
        if (IsAlpha(next))
        {
            _position += 2;
            return ReadTag(end: true);
        }

        if (next == '>')
        {
            _errors.Report("missing-end-tag-name");
            _position += 3;
            return null;
        }

        _errors.Report("invalid-first-character-of-tag-name");
        _position += 2;
        return ReadBogusComment();
    }

    private HtmlToken? ReadMarkupDeclaration()
    {
        if (Matches(_position + 2, "--", ignoreCase: false))
        {
            _position += 4;
            return ReadComment();
        }

        if (Matches(_position + 2, "DOCTYPE", ignoreCase: true))
        {
            _position += 9;
            return ReadDoctype();
        }

        if (Matches(_position + 2, "[CDATA[", ignoreCase: false))
        {
            if (AllowCData)
            {
                _position += 9;
                var end = _input.IndexOf("]]>", _position, StringComparison.Ordinal);
                string data;
                if (end < 0)
                {
                    _errors.Report("eof-in-cdata");
                    data = _input.Substring(_position);
                    _position = _input.Length;
                }
                else
                {
                    data = _input.Substring(_position, end - _position);
                    _position = end + 3;
                }

                return data.Length == 0 ? null : Characters(data.Replace('\0', '\uFFFD'));
            }

            _errors.Report("cdata-in-html-content");
            _position += 2;
            return ReadBogusComment();
        }

        _errors.Report("incorrectly-opened-comment");
        _position += 2;
        return ReadBogusComment();
    }

    private HtmlToken ReadBogusComment()
    {
        var end = IndexOfChar('>', _position);
        string data;
        if (end < 0)
        {
            data = _input.Substring(_position);
            _position = _input.Length;
        }
        else
        {
            data = _input.Substring(_position, end - _position);
            _position = end + 1;
        }

        return new HtmlToken(HtmlTokenKind.Comment) { Data = data.Replace('\0', '\uFFFD') };
    }

    private HtmlToken ReadComment()
    {
        if (_position < _input.Length && _input[_position] == '>')
        {
            _errors.Report("abrupt-closing-of-empty-comment");
            _position++;
            return new HtmlToken(HtmlTokenKind.Comment);
        }

        if (Matches(_position, "->", ignoreCase: false))
        {
            _errors.Report("abrupt-closing-of-empty-comment");
            _position += 2;
            return new HtmlToken(HtmlTokenKind.Comment);
        }

        var start = _position;
        var at = start;
        while (true)
        {
            var dashes = _input.IndexOf("--", at, StringComparison.Ordinal);
            if (dashes < 0)
            {
                _errors.Report("eof-in-comment");
                _position = _input.Length;
                return Comment(TrimPendingDashes(_input.Substring(start)));
            }

            if (dashes + 2 < _input.Length && _input[dashes + 2] == '>')
            {
                _position = dashes + 3;
                return Comment(_input.Substring(start, dashes - start));
            }

            if (Matches(dashes + 2, "!>", ignoreCase: false))
            {
                _errors.Report("incorrectly-closed-comment");
                _position = dashes + 4;
                return Comment(_input.Substring(start, dashes - start));
            }

            if (dashes + 2 >= _input.Length)
            {
                _errors.Report("eof-in-comment");
                _position = _input.Length;
                return Comment(TrimPendingDashes(_input.Substring(start)));
            }

            at = dashes + 1;
        }
    }

    // The dashes (and the bang) of a comment end that the input cuts off are not data: the tokenizer is still in the states that wait for the rest of it.
    private static string TrimPendingDashes(string data)
    {
        if (data.EndsWith("--!", StringComparison.Ordinal))
        {
            return data.Substring(0, data.Length - 3);
        }

        if (data.EndsWith("--", StringComparison.Ordinal))
        {
            return data.Substring(0, data.Length - 2);
        }

        return data.Length > 0 && data[data.Length - 1] == '-' ? data.Substring(0, data.Length - 1) : data;
    }

    private HtmlToken Comment(string data)
    {
        if (data.AsSpan().IndexOf("<!--".AsSpan(), StringComparison.Ordinal) >= 0)
        {
            _errors.Report("nested-comment");
        }

        return new HtmlToken(HtmlTokenKind.Comment) { Data = data.Replace('\0', '\uFFFD') };
    }

    private HtmlToken ReadDoctype()
    {
        var token = new HtmlToken(HtmlTokenKind.Doctype);
        SkipSpace();
        if (_position >= _input.Length)
        {
            _errors.Report("eof-in-doctype");
            token.ForceQuirks = true;
            return token;
        }

        if (_input[_position] == '>')
        {
            _errors.Report("missing-doctype-name");
            token.ForceQuirks = true;
            _position++;
            return token;
        }

        var start = _position;
        while (_position < _input.Length && !IsSpace(_input[_position]) && _input[_position] != '>')
        {
            _position++;
        }

        token.Data = Lower(_input.Substring(start, _position - start));
        SkipSpace();
        if (_position >= _input.Length)
        {
            _errors.Report("eof-in-doctype");
            token.ForceQuirks = true;
            return token;
        }

        if (_input[_position] == '>')
        {
            _position++;
            return token;
        }

        if (Matches(_position, "PUBLIC", ignoreCase: true))
        {
            _position += 6;
            token.PublicId = ReadQuoted(token) ?? string.Empty;
            SkipSpace();
            token.SystemId = ReadQuoted(token, optional: true);
        }
        else if (Matches(_position, "SYSTEM", ignoreCase: true))
        {
            _position += 6;
            token.SystemId = ReadQuoted(token) ?? string.Empty;
        }
        else
        {
            _errors.Report("invalid-character-sequence-after-doctype-name");
            token.ForceQuirks = true;
        }

        var end = IndexOfChar('>', _position);
        if (end < 0)
        {
            _errors.Report("eof-in-doctype");
            token.ForceQuirks = true;
            _position = _input.Length;
        }
        else
        {
            _position = end + 1;
        }

        return token;
    }

    private string? ReadQuoted(HtmlToken token, bool optional = false)
    {
        SkipSpace();
        if (_position >= _input.Length || _input[_position] is not ('"' or '\''))
        {
            if (!optional)
            {
                _errors.Report("missing-quote-before-doctype-identifier");
                token.ForceQuirks = true;
            }

            return null;
        }

        var quote = _input[_position++];
        var end = IndexOfChar(quote, _position);
        if (end < 0)
        {
            _errors.Report("eof-in-doctype");
            token.ForceQuirks = true;
            var rest = _input.Substring(_position);
            _position = _input.Length;
            return rest;
        }

        var value = _input.Substring(_position, end - _position);
        _position = end + 1;
        return value;
    }

    private void SkipSpace()
    {
        while (_position < _input.Length && IsSpace(_input[_position]))
        {
            _position++;
        }
    }

    // Reads a start or end tag; the position is at the first character of the name.
    private HtmlToken? ReadTag(bool end)
    {
        var start = _position;
        while (
            _position < _input.Length
            && !IsSpace(_input[_position])
            && _input[_position] != '/'
            && _input[_position] != '>'
        )
        {
            _position++;
        }

        var token = new HtmlToken(end ? HtmlTokenKind.EndTag : HtmlTokenKind.StartTag)
        {
            Data = Lower(_input.Substring(start, _position - start)),
        };
        while (true)
        {
            SkipSpace();
            if (_position >= _input.Length)
            {
                _errors.Report("eof-in-tag");
                return null;
            }

            var c = _input[_position];
            if (c == '>')
            {
                _position++;
                break;
            }

            if (c == '/')
            {
                _position++;
                if (_position < _input.Length && _input[_position] == '>')
                {
                    token.SelfClosing = true;
                    _position++;
                    break;
                }

                _errors.Report("unexpected-solidus-in-tag");
                continue;
            }

            ReadAttribute(token);
        }

        if (end)
        {
            if (token.Attributes.Count > 0)
            {
                _errors.Report("end-tag-with-attributes");
            }

            if (token.SelfClosing)
            {
                _errors.Report("end-tag-with-trailing-solidus");
            }
        }

        return token;
    }

    private void ReadAttribute(HtmlToken token)
    {
        var start = _position;
        if (_input[_position] == '=')
        {
            _errors.Report("unexpected-equals-sign-before-attribute-name");
            _position++;
        }

        while (_position < _input.Length)
        {
            var c = _input[_position];
            if (IsSpace(c) || c is '/' or '>' or '=')
            {
                break;
            }

            if (c is '"' or '\'' or '<')
            {
                _errors.Report("unexpected-character-in-attribute-name");
            }

            _position++;
        }

        var name = Lower(_input.Substring(start, _position - start));
        SkipSpace();
        var value = string.Empty;
        if (_position < _input.Length && _input[_position] == '=')
        {
            _position++;
            SkipSpace();
            value = ReadAttributeValue();
        }

        if (!token.TryReserve(name))
        {
            _errors.Report("duplicate-attribute");
            return;
        }

        token.Attributes.Add(new HtmlAttribute(name, string.Empty, string.Empty, value));
    }

    private string ReadAttributeValue()
    {
        var text = new StringBuilder();
        if (_position >= _input.Length)
        {
            return string.Empty;
        }

        var quote = _input[_position];
        if (quote is '"' or '\'')
        {
            _position++;
            while (_position < _input.Length && _input[_position] != quote)
            {
                if (_input[_position] == '&')
                {
                    ReadCharacterReference(text, attribute: true);
                }
                else
                {
                    _ = text.Append(_input[_position++] == '\0' ? '\uFFFD' : _input[_position - 1]);
                }
            }

            if (_position >= _input.Length)
            {
                return string.Empty;
            }

            _position++;
            if (
                _position < _input.Length
                && !IsSpace(_input[_position])
                && _input[_position] != '/'
                && _input[_position] != '>'
            )
            {
                _errors.Report("missing-whitespace-between-attributes");
            }

            return text.ToString();
        }

        if (_input[_position] == '>')
        {
            _errors.Report("missing-attribute-value");
            return string.Empty;
        }

        while (_position < _input.Length && !IsSpace(_input[_position]) && _input[_position] != '>')
        {
            var c = _input[_position];
            if (c == '&')
            {
                ReadCharacterReference(text, attribute: true);
                continue;
            }

            if (c is '"' or '\'' or '<' or '=' or '`')
            {
                _errors.Report("unexpected-character-in-unquoted-attribute-value");
            }

            _ = text.Append(c == '\0' ? '\uFFFD' : c);
            _position++;
        }

        return text.ToString();
    }

    // The RCDATA, RAWTEXT, and script data states: text up to the appropriate end tag.
    private HtmlToken? ReadRaw(bool decode)
    {
        var end = FindEndTag();
        if (end == _position)
        {
            State = HtmlTokenizerState.Data;
            _position += 2;
            return ReadTag(end: true);
        }

        var limit = end < 0 ? _input.Length : end;
        var text = new StringBuilder();
        while (_position < limit)
        {
            var c = _input[_position];
            if (decode && c == '&')
            {
                ReadCharacterReference(text, attribute: false);
            }
            else
            {
                _ = text.Append(c == '\0' ? '\uFFFD' : c);
                _position++;
            }
        }

        return Characters(text.ToString());
    }

    private HtmlToken ReadPlaintext()
    {
        var text = _input.Substring(_position).Replace('\0', '\uFFFD');
        _position = _input.Length;
        return Characters(text);
    }

    // The script data states: finds the "</script" that ends the element, or -1. The states are script data, escaped (after "<!--"), and double
    // escaped (after "<script" inside an escaped text); "-->" leaves both escaped states, and "</script" leaves the double escaped one.
    private int FindScriptEnd()
    {
        var escaped = false;
        var doubleEscaped = false;
        var dashes = 0;
        var i = _position;
        while (i < _input.Length)
        {
            var c = _input[i];
            if (c == '-')
            {
                dashes = escaped ? dashes + 1 : 0;
                i++;
                continue;
            }

            if (c == '>')
            {
                if (escaped && dashes >= 2)
                {
                    escaped = false;
                    doubleEscaped = false;
                }

                dashes = 0;
                i++;
                continue;
            }

            dashes = 0;
            if (c != '<')
            {
                i++;
                continue;
            }

            if (!escaped && Matches(i + 1, "!--", ignoreCase: false))
            {
                escaped = true;

                // The two dashes of the opening count: "<!-->" and "<!--->" close the escape at once.
                dashes = 2;
                i += 4;
                continue;
            }

            if (Matches(i + 1, "/script", ignoreCase: true) && IsTagNameEnd(i + 8))
            {
                if (!doubleEscaped)
                {
                    return i;
                }

                doubleEscaped = false;
                i += 8;
                continue;
            }

            if (escaped && !doubleEscaped && Matches(i + 1, "script", ignoreCase: true) && IsTagNameEnd(i + 7))
            {
                doubleEscaped = true;
                i += 7;
                continue;
            }

            i++;
        }

        return -1;
    }

    private bool IsTagNameEnd(int at) => at < _input.Length && (IsSpace(_input[at]) || _input[at] is '/' or '>');

    private int FindEndTag()
    {
        if (State == HtmlTokenizerState.ScriptData)
        {
            return FindScriptEnd();
        }

        var at = _position;
        while (true)
        {
            var found = _input.IndexOf("</", at, StringComparison.Ordinal);
            if (found < 0)
            {
                return -1;
            }

            var after = found + 2 + _lastStartTag.Length;
            if (
                Matches(found + 2, _lastStartTag, ignoreCase: true)
                && after < _input.Length
                && (IsSpace(_input[after]) || _input[after] is '/' or '>')
            )
            {
                return found;
            }

            at = found + 2;
        }
    }

    // Consumes a character reference at an ampersand and appends what it stands for (13.2.5.72 and following).
    private void ReadCharacterReference(StringBuilder text, bool attribute)
    {
        var next = _position + 1 < _input.Length ? _input[_position + 1] : '\0';
        if (next == '#')
        {
            ReadNumericReference(text);
            return;
        }

        if (!IsAlphanumeric(next))
        {
            _ = text.Append('&');
            _position++;
            return;
        }

        var nameStart = _position + 1;
        var nameEnd = nameStart;
        while (nameEnd < _input.Length && nameEnd - nameStart < LongestName && IsAlphanumeric(_input[nameEnd]))
        {
            nameEnd++;
        }

        var name = _input.Substring(nameStart, nameEnd - nameStart);
        if (nameEnd < _input.Length && _input[nameEnd] == ';')
        {
            var index = Array.BinarySearch(Html5CharacterReferences.Names, name, StringComparer.Ordinal);
            if (index >= 0)
            {
                _ = text.Append(Html5CharacterReferences.Values[index]);
                _position = nameEnd + 1;
                return;
            }
        }

        for (var length = Math.Min(name.Length, LongestLegacy); length >= 2; length--)
        {
            var prefix = name.Substring(0, length);
            if (Array.BinarySearch(Legacy, prefix, StringComparer.Ordinal) < 0)
            {
                continue;
            }

            var after = nameStart + length < _input.Length ? _input[nameStart + length] : '\0';
            if (attribute && (after == '=' || IsAlphanumeric(after)))
            {
                break;
            }

            _errors.Report("missing-semicolon-after-character-reference");
            _ = text.Append(
                Html5CharacterReferences.Values[
                    Array.BinarySearch(Html5CharacterReferences.Names, prefix, StringComparer.Ordinal)
                ]
            );
            _position = nameStart + length;
            return;
        }

        if (nameEnd < _input.Length && _input[nameEnd] == ';')
        {
            _errors.Report("unknown-named-character-reference");
        }

        _ = text.Append('&');
        _position++;
    }

    private void ReadNumericReference(StringBuilder text)
    {
        var at = _position + 2;
        var hex = at < _input.Length && _input[at] is 'x' or 'X';
        if (hex)
        {
            at++;
        }

        var digits = at;
        long value = 0;
        while (at < _input.Length && (hex ? Uri.IsHexDigit(_input[at]) : _input[at] is >= '0' and <= '9'))
        {
            if (value <= 0x10FFFF)
            {
                value = (value * (hex ? 16 : 10)) + DigitValue(_input[at]);
            }

            at++;
        }

        if (at == digits)
        {
            _errors.Report("absence-of-digits-in-numeric-character-reference");
            _ = text.Append(_input, _position, at - _position);
            _position = at;
            return;
        }

        if (at < _input.Length && _input[at] == ';')
        {
            at++;
        }
        else
        {
            _errors.Report("missing-semicolon-after-character-reference");
        }

        _position = at;
        if (value == 0)
        {
            _errors.Report("null-character-reference");
            _ = text.Append('\uFFFD');
        }
        else if (value > 0x10FFFF)
        {
            _errors.Report("character-reference-outside-unicode-range");
            _ = text.Append('\uFFFD');
        }
        else if (value is >= 0xD800 and <= 0xDFFF)
        {
            _errors.Report("surrogate-character-reference");
            _ = text.Append('\uFFFD');
        }
        else if (value is >= 0x80 and <= 0x9F)
        {
            _errors.Report("control-character-reference");
            _ = text.Append(HtmlEncoding.Windows1252Character((int)value));
        }
        else
        {
            if (
                value is >= 0xFDD0 and <= 0xFDEF
                || (value & 0xFFFE) == 0xFFFE
                || (value < 0x20 && value is not (0x09 or 0x0A or 0x0C))
                || value == 0x7F
            )
            {
                _errors.Report("invalid-character-reference");
            }

            _ = text.Append(char.ConvertFromUtf32((int)value));
        }
    }
}
