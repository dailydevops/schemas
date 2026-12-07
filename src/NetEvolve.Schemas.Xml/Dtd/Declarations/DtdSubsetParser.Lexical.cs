namespace NetEvolve.Schemas.Xml.Dtd.Declarations;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Dtd.Attributes;
using NetEvolve.Schemas.Xml.Text.CharClasses;

internal sealed partial class DtdSubsetParser
{
    private static readonly char[] ReferenceStarts = ['&', '%'];

    private static bool IsSpace(char c) => WhitespaceNormalizer.IsXmlSpace(c);

    private bool Fail(XmlErrorCode code)
    {
        _error ??= code;
        return false;
    }

    // A parameter-entity reference where a declaration part is expected violates WFC PEs in Internal Subset.
    private bool FailHere() =>
        Fail(_pos < _text.Length && _text[_pos] == '%' ? XmlErrorCodes.XML0019 : XmlErrorCodes.XML0011);

    // White space only.
    private bool SkipPlainSpaces()
    {
        var any = false;
        while (true)
        {
            while (_pos < _text.Length && IsSpace(_text[_pos]))
            {
                _pos++;
                any = true;
            }

            if (_pos < _text.Length || !Have(1))
            {
                return any;
            }
        }
    }

    // White space inside a declaration; in external text a parameter-entity reference is included with the white space
    // that surrounds its replacement text (section 4.4.8), and the end of an included text counts as white space.
    private bool SkipSpaces()
    {
        var any = SkipPlainSpaces();

        return _inExternal ? SkipIncludedSpaces(any) : any;
    }

    private bool RequireSpace() => SkipSpaces() || FailHere();

    private bool Match(string keyword)
    {
        if (_text.Length - _pos < keyword.Length)
        {
            _ = Have(keyword.Length);
        }

        if (string.CompareOrdinal(_text, _pos, keyword, 0, keyword.Length) != 0)
        {
            return false;
        }

        _pos += keyword.Length;
        return true;
    }

    private bool Current(char c) => (_pos < _text.Length || Have(1)) && _text[_pos] == c;

    // Production 5.
    private bool ScanName(out string name)
    {
        name = string.Empty;
        var length = XmlNameClass.NameLength(_nameEdition, _text.AsSpan(_pos));

        // The name may go on in the next chunk; its last character may begin a surrogate pair.
        while (
            length + 1 >= _text.Length - _pos
            && length <= _limits.MaxNameLength
            && _source is { IsEnd: false }
            && _error is null
        )
        {
            if (!Refill())
            {
                return false;
            }

            length = XmlNameClass.NameLength(_nameEdition, _text.AsSpan(_pos));
        }

        if (length == 0)
        {
            return FailHere();
        }

        if (length > _limits.MaxNameLength)
        {
            return Fail(XmlErrorCodes.XML1105);
        }

        name = _text.Substring(_pos, length);
        _pos += length;
        return true;
    }

    // Namespaces in XML 1.0: an entity name and a notation name are NCNames, so a colon is an error.
    private bool ScanNcName(out string name) =>
        ScanName(out name) && (name.AsSpan().IndexOf(':') < 0 || Fail(XmlErrorCodes.XML3004));

    // Production 7.
    private bool ScanNmtoken(out string token)
    {
        token = string.Empty;

        // The length so far, from the position: a refill moves the window but keeps the position at its start.
        var length = 0;
        while (true)
        {
            if (_pos + length + 1 >= _text.Length)
            {
                _ = Have(length + 2);
            }

            if (_pos + length >= _text.Length)
            {
                break;
            }

            var c = _text[_pos + length];
            if (
                char.IsHighSurrogate(c)
                && _pos + length + 1 < _text.Length
                && char.IsLowSurrogate(_text[_pos + length + 1])
            )
            {
                if (!XmlNameClass.IsNameChar(_nameEdition, char.ConvertToUtf32(c, _text[_pos + length + 1])))
                {
                    break;
                }

                length += 2;
            }
            else if (XmlNameClass.IsNameChar(_nameEdition, c))
            {
                length++;
            }
            else
            {
                break;
            }
        }

        if (length == 0)
        {
            return FailHere();
        }

        if (length > _limits.MaxNameLength)
        {
            return Fail(XmlErrorCodes.XML1105);
        }

        token = _text.Substring(_pos, length);
        _pos += length;
        return true;
    }

    // The raw text between matching quotes; `_pos` ends after the closing quote.
    private bool ScanQuoted(out string value)
    {
        value = string.Empty;
        if (!Have(1) || _text[_pos] is not ('"' or '\''))
        {
            return FailHere();
        }

        // The offset of the closing quote from the first character of the literal; the window may be refilled while it is looked for.
        var quote = _text[_pos];
        var close = _text.AsSpan(_pos + 1).IndexOf(quote);
        while (close < 0)
        {
            var scanned = _text.Length - _pos - 1;
            if (_source is not { IsEnd: false } || _error is not null || !Refill())
            {
                return Fail(XmlErrorCodes.XML0011);
            }

            close = _text.AsSpan(_pos + 1 + scanned).IndexOf(quote);
            if (close >= 0)
            {
                close += scanned;
            }
        }

        value = _text.Substring(_pos + 1, close);
        _pos += close + 2;
        return true;
    }

    // Production 12: only PubidChar is allowed.
    private bool ScanPublicLiteral(out string value)
    {
        if (!ScanQuoted(out value))
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!XmlCharClass.IsPubidChar(c))
            {
                return Fail(XmlErrorCodes.XML0011);
            }
        }

        return true;
    }

    // Production 75 (and 83 when `publicOnly`): SYSTEM literal, or PUBLIC literal and an optional or required literal.
    private bool ScanExternalId(bool publicOnly, out string? publicId, out string? systemId)
    {
        publicId = null;
        systemId = null;
        if (Match("SYSTEM"))
        {
            if (!RequireSpace() || !ScanQuoted(out var system))
            {
                return false;
            }

            systemId = system;
            return true;
        }

        if (!Match("PUBLIC"))
        {
            return FailHere();
        }

        if (!RequireSpace() || !ScanPublicLiteral(out var pub))
        {
            return false;
        }

        publicId = pub;
        if (!SkipSpaces() || !Have(1) || _text[_pos] is not ('"' or '\''))
        {
            // A notation may carry only the public identifier (production 83); the declaration ends after optional white space.
            return publicOnly || FailHere();
        }

        if (!ScanQuoted(out var sys))
        {
            return false;
        }

        systemId = sys;
        return true;
    }

    // Reads the reference at `amp` of `source` (productions 66 and 68): `expansion` is the character of a character
    // reference, null for an entity reference, which stays as written.
    private bool ReadReference(string source, int amp, out int next, out string? expansion)
    {
        expansion = null;
        next = amp + 1;
        if (next < source.Length && source[next] == '#')
        {
            next++;
            var hex = next < source.Length && source[next] == 'x';
            if (hex)
            {
                next++;
            }

            var start = next;
            long value = 0;
            while (next < source.Length && DigitValue(source[next], hex) is var digit and >= 0)
            {
                value = Math.Min((value * (hex ? 16 : 10)) + digit, 0x110000);
                next++;
            }

            if (next == start || next >= source.Length || source[next] != ';')
            {
                return Fail(XmlErrorCodes.XML0011);
            }

            next++;

            // XML 1.1 section 4.1: a reference to a restricted character is legal, in an entity of version 1.1.
            if (!(Xml11 ? XmlCharClass.IsChar11((int)value) : XmlCharClass.IsChar((int)value)))
            {
                return Fail(XmlErrorCodes.XML0009);
            }

            expansion = char.ConvertFromUtf32((int)value);
            return true;
        }

        var length = XmlNameClass.NameLength(_nameEdition, source.AsSpan(next));
        if (length == 0 || next + length >= source.Length || source[next + length] != ';')
        {
            return Fail(XmlErrorCodes.XML0011);
        }

        next += length + 1;
        return true;
    }

    private static int DigitValue(char c, bool hex) =>
        c is >= '0' and <= '9' ? c - '0'
        : hex && c is >= 'a' and <= 'f' ? c - 'a' + 10
        : hex && c is >= 'A' and <= 'F' ? c - 'A' + 10
        : -1;

    // The version of the text that is parsed: the entity that is read when it is external text (its own text declaration),
    // otherwise the document entity, which holds the internal subset and the replacement texts declared in it.
    private bool Xml11 => _source?.IsXml11 ?? _documentXml11;

    // Section 2.11 of XML 1.1, for the internal subset of a document of that version: CR LF, CR NEL, a lone CR, a lone
    // NEL, and a lone LINE SEPARATOR become LF. A character reference is text at this point, so it is not changed.
    private static string NormalizeLineEnds11(string text)
    {
        if (text.AsSpan().IndexOfAny('\r', '\u0085', (char)0x2028) < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\r' && !XmlCharClass.IsXml11LineEnd(text[i]))
            {
                _ = builder.Append(text[i]);
                continue;
            }

            _ = builder.Append('\n');
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] is '\n' or '\u0085')
            {
                i++;
            }
        }

        return builder.ToString();
    }

    // Section 2.11: CR LF and a lone CR become LF. The entity value does this before character references are expanded
    // (section 4.5), so a carriage return in the replacement text comes only from a character reference.
    private static string NormalizeLineEnds(string text)
    {
        var first = text.AsSpan().IndexOf('\r');
        if (first < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        _ = builder.Append(text, 0, first);
        for (var i = first; i < text.Length; i++)
        {
            if (text[i] != '\r')
            {
                _ = builder.Append(text[i]);
                continue;
            }

            _ = builder.Append('\n');
            if (i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
            }
        }

        return builder.ToString();
    }

    // Production 9: the replacement text has character references expanded; a parameter-entity reference is not allowed in the
    // internal subset, in external text it is included, and general-entity references are bypassed.
    private bool ScanEntityValue(out string value)
    {
        if (!ScanQuoted(out var literal))
        {
            value = string.Empty;
            return false;
        }

        var raw = NormalizeLineEnds(literal);
        value = raw;
        if (raw.IndexOfAny(ReferenceStarts) < 0)
        {
            return true;
        }

        var builder = new StringBuilder(raw.Length);
        if (!AppendEntityValue(builder, raw, 0))
        {
            return false;
        }

        value = builder.ToString();
        return true;
    }

    // Appends `raw` to the replacement text; `level` counts the parameter entities that are included at this point.
    private bool AppendEntityValue(StringBuilder builder, string raw, int level)
    {
        var i = 0;
        while (i < raw.Length)
        {
            // The text up to the next reference is appended in one piece.
            var run = raw.AsSpan(i).IndexOfAny('%', '&');
            if (run != 0)
            {
                var count = run < 0 ? raw.Length - i : run;
                _ = builder.Append(raw, i, count);
                i += count;
                continue;
            }

            if (raw[i] == '%')
            {
                if (!_inExternal)
                {
                    return Fail(XmlErrorCodes.XML0019);
                }

                if (!IncludeParameterEntity(builder, raw, i, level, out var included))
                {
                    return false;
                }

                i = included;
                continue;
            }

            if (!ReadReference(raw, i, out var next, out var expansion))
            {
                return false;
            }

            _ = builder.Append(expansion ?? raw.Substring(i, next - i));
            i = next;
        }

        return true;
    }

    // Production 10: the literal stays as written (XML-16 expands and normalizes it); `<` is not allowed.
    private bool ScanAttributeValue(out string value)
    {
        if (!ScanQuoted(out value))
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '<')
            {
                return Fail(XmlErrorCodes.XML0013);
            }

            if (value[i] == '&')
            {
                if (!ReadReference(value, i, out var next, out _) || !IsDeclaredBefore(value, i, next))
                {
                    return false;
                }

                i = next - 1;
            }
        }

        return true;
    }

    // Section 4.1, Entity Declared: a default value may refer only to a general entity that an earlier declaration binds, where
    // no other declaration can exist (no external subset, no parameter-entity reference so far).
    private bool IsDeclaredBefore(string value, int amp, int next)
    {
        var name = value.AsSpan(amp + 1, next - amp - 2);
        if (
            name[0] == '#'
            || DtdDefaultReferences.IsPredefined(name)
            || _inExternal
            || _builder.HasExternalSubset
            || _builder.HasParameterEntityReferences
            || _builder.IsGeneralEntityDeclared(name.ToString())
        )
        {
            return true;
        }

        return Fail(XmlErrorCodes.XML0008);
    }
}
