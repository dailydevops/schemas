namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Position;
using NetEvolve.Schemas.Xml.Reader.References;
using NetEvolve.Schemas.Xml.Text.CharClasses;

internal partial struct XmlTokenizer
{
#if NET
    private static readonly System.Buffers.SearchValues<char> TextStops = System.Buffers.SearchValues.Create("<&\r\n]");
    private static readonly System.Buffers.SearchValues<char> CDataStops = System.Buffers.SearchValues.Create("\r\n]");
    private static readonly System.Buffers.SearchValues<char> DoubleQuoteStops = System.Buffers.SearchValues.Create(
        "\"&<\t\r\n"
    );
    private static readonly System.Buffers.SearchValues<char> SingleQuoteStops = System.Buffers.SearchValues.Create(
        "'&<\t\r\n"
    );
#else
    private static readonly char[] TextStops = ['<', '&', '\r', '\n', ']'];
    private static readonly char[] CDataStops = ['\r', '\n', ']'];
    private static readonly char[] DoubleQuoteStops = ['"', '&', '<', '\t', '\r', '\n'];
    private static readonly char[] SingleQuoteStops = ['\'', '&', '<', '\t', '\r', '\n'];
#endif

    // The stop sets of a version 1.1 document add NEL (U+0085) and LINE SEPARATOR (U+2028); the sets above are never edited.
#if NET
    private static readonly System.Buffers.SearchValues<char> TextStops11 = System.Buffers.SearchValues.Create(
        "<&\r\n\u0085\u2028]"
    );
    private static readonly System.Buffers.SearchValues<char> CDataStops11 = System.Buffers.SearchValues.Create(
        "\r\n\u0085\u2028]"
    );
    private static readonly System.Buffers.SearchValues<char> DoubleQuoteStops11 = System.Buffers.SearchValues.Create(
        "\"&<\t\r\n\u0085\u2028"
    );
    private static readonly System.Buffers.SearchValues<char> SingleQuoteStops11 = System.Buffers.SearchValues.Create(
        "'&<\t\r\n\u0085\u2028"
    );

    // The attribute value stop set of the document version.
    private readonly System.Buffers.SearchValues<char> AttributeStopsOf(char quote) =>
#else
    private static readonly char[] TextStops11 = ['<', '&', '\r', '\n', '\u0085', '\u2028', ']'];
    private static readonly char[] CDataStops11 = ['\r', '\n', '\u0085', '\u2028', ']'];
    private static readonly char[] DoubleQuoteStops11 = ['"', '&', '<', '\t', '\r', '\n', '\u0085', '\u2028'];
    private static readonly char[] SingleQuoteStops11 = ['\'', '&', '<', '\t', '\r', '\n', '\u0085', '\u2028'];

    // The attribute value stop set of the document version.
    private readonly char[] AttributeStopsOf(char quote) =>
#endif
        _xml11
            ? (quote == '"' ? DoubleQuoteStops11 : SingleQuoteStops11)
            : (quote == '"' ? DoubleQuoteStops : SingleQuoteStops);

    // Section 2.11 of XML 1.1: NEL and LINE SEPARATOR are line ends, white space inside markup included.
    private readonly bool IsLineEnd11(char c) => _xml11 && XmlCharClass.IsXml11LineEnd(c);

    // The first character that is not a Char of the document version. A 1.1 document also rejects the restricted characters
    // (section 2.2); replacement text allows them, because they can only have come from a character reference, which the
    // declaration of the entity value already checked (section 4.1).
    private readonly int IndexOfIllegal(ReadOnlySpan<char> text) =>
        _replacementText ? XmlCharClass.IndexOfNonChar11(text)
        : _xml11 ? XmlCharClass.IndexOfRestrictedOrNonChar(text)
        : XmlCharClass.IndexOfNonChar(text);

    // White space of the markup of the document version; NEL and LINE SEPARATOR count in a 1.1 document.
    private readonly int SkipMarkupSpaces(ReadOnlySpan<char> input, int pos)
    {
        pos = SkipSpaces(input, pos);
        while (pos < input.Length && IsLineEnd11(input[pos]))
        {
            pos = SkipSpaces(input, pos + 1);
        }

        return pos;
    }

    // The version 1.1 line end: CRLF, CR NEL, a lone CR, NEL, or LINE SEPARATOR is one token. A CR at the end of non-final input
    // is held back until the next character is known, now also for the pair CR NEL.
    private static Scan ScanLineBreak11(
        ReadOnlySpan<char> input,
        ref int pos,
        bool isFinal,
        XmlTokenKind kind,
        char replacement,
        out XmlToken token
    )
    {
        token = default;
        if (input[pos] == '\r')
        {
            if (pos + 1 >= input.Length && !isFinal)
            {
                return Scan.NeedMore;
            }

            pos += pos + 1 < input.Length && input[pos + 1] is '\n' or '\u0085' ? 2 : 1;
        }
        else
        {
            pos++;
        }

        token = XmlToken.Inline(kind, replacement);
        return Scan.Token;
    }

    // The position after `text` in a version 1.1 document: CRLF, CR NEL, a lone CR, LF, NEL, and LINE SEPARATOR are one line break
    // each, even when a consumed span ends between the CR and the second character; the offset still counts every character.
    private static void AdvanceXml11(
        ReadOnlySpan<char> text,
        ref int line,
        ref int column,
        ref long offset,
        ref bool afterCr
    )
    {
        foreach (var c in text)
        {
            offset++;
            var skip = afterCr && c is '\n' or '\u0085';
            afterCr = c == '\r';
            if (skip)
            {
                continue;
            }

            if (c is '\r' or '\n' or '\u0085' or '\u2028')
            {
                line = Math.Min(line + 1, XmlLineTracker.MaxZeroBased);
                column = 0;
            }
            else if (column < XmlLineTracker.MaxZeroBased)
            {
                column++;
            }
        }
    }

    // A line break (CRLF, CR, or LF) is one token; a CR at the end of non-final input is held back until the next character is known.
    // In replacement text the line ends were normalized when the entity value was declared, so a CR is a character that came
    // from a character reference and is reported as it is, without pairing with a following LF (section 4.5, #645).
    private Scan ScanLineBreak(
        ReadOnlySpan<char> input,
        ref int pos,
        bool isFinal,
        XmlTokenKind kind,
        char replacement,
        out XmlToken token
    )
    {
        token = default;
        if (_replacementText)
        {
            token = XmlToken.Inline(kind, input[pos++]);
            return Scan.Token;
        }

        if (_xml11)
        {
            return ScanLineBreak11(input, ref pos, isFinal, kind, replacement, out token);
        }

        if (input[pos] == '\r')
        {
            if (pos + 1 >= input.Length && !isFinal)
            {
                return Scan.NeedMore;
            }

            pos += pos + 1 < input.Length && input[pos + 1] == '\n' ? 2 : 1;
        }
        else
        {
            pos++;
        }

        token = XmlToken.Inline(kind, replacement);
        return Scan.Token;
    }

    // Productions 14 and 18 to 21: a literal run of character data or CDATA content.
    private Scan ScanCharData(ReadOnlySpan<char> input, ref int pos, bool isFinal, bool cdata, out XmlToken token)
    {
        token = default;
        var stops = _xml11 ? (cdata ? CDataStops11 : TextStops11) : (cdata ? CDataStops : TextStops);
        var end = FindCharDataEnd(input, pos, isFinal, stops, out var terminator);
        if (end == input.Length && !isFinal && end > pos && char.IsHighSurrogate(input[end - 1]))
        {
            end--;
        }

        if (end == pos)
        {
            if (terminator != pos)
            {
                return Scan.NeedMore;
            }

            if (!cdata)
            {
                return Fail(input, pos, XmlErrorCodes.XML0004);
            }

            pos += 3;
            _mode = Mode.Content;
            return Scan.Continue;
        }

        // The characters before an invalid one are a token of their own, so the events before the error do not depend on the chunk edges.
        var bad = IndexOfIllegal(input.Slice(pos, end - pos));
        if (bad == 0)
        {
            return Fail(input, pos, XmlErrorCodes.XML0002);
        }

        if (bad > 0)
        {
            end = pos + bad;
        }

        end = CapRun(input, pos, end);
        token = new XmlToken(cdata ? XmlTokenKind.CData : XmlTokenKind.Text, pos, end - pos);
        pos = end;
        return Scan.Token;
    }

    // Finds where the literal run ends. A trailing "]" or "]]" of non-final input is held back, so "]]>" is never split;
    // `terminator` is the offset of a complete "]]>" at the end of the run, otherwise -1.
    private static int FindCharDataEnd(
        ReadOnlySpan<char> input,
        int pos,
        bool isFinal,
#if NET
        System.Buffers.SearchValues<char> stops,
#else
        char[] stops,
#endif
        out int terminator
    )
    {
        terminator = -1;
        var i = pos;
        while (true)
        {
            var offset = input.Slice(i).IndexOfAny(stops);
            if (offset < 0)
            {
                return input.Length;
            }

            i += offset;
            if (input[i] != ']')
            {
                return i;
            }

            if (i + 2 < input.Length)
            {
                if (input[i + 1] == ']' && input[i + 2] == '>')
                {
                    terminator = i;
                    return i;
                }

                i++;
            }
            else if (isFinal)
            {
                i++;
            }
            else
            {
                return i;
            }
        }
    }

    // Production 66 and 68 with the five predefined entities. The whole name run is read first, so the code never depends on
    // a chunk edge; the hint is the examined offset from the ampersand.
    private Scan ScanReference(ReadOnlySpan<char> input, ref int pos, bool isFinal, int hint, out XmlToken token)
    {
        token = default;
        var runStart = pos + 1;
        var i = Math.Max(runStart, pos + hint);
        if (i == runStart && i < input.Length && input[i] == '#')
        {
            i++;
        }

        i = ScanNameChars(input, i, isFinal, out var incomplete);
        if (i - runStart > _limits.MaxNameLength)
        {
            return Fail(input, runStart, XmlErrorCodes.XML1105);
        }

        if (incomplete || i >= input.Length)
        {
            _hint = i - pos;
            return Pending(input, isFinal);
        }

        if (input[i] != ';')
        {
            return Fail(input, i, XmlErrorCodes.XML0016);
        }

        var error = XmlReferenceResolver.TryParseReference(
            input.Slice(pos, i + 1 - pos),
            out _,
            out var codePoint,
            _nameEdition,
            _xml11 || _replacementText
        );
        if (error is null)
        {
            token = XmlToken.InlineCodePoint(XmlTokenKind.Reference, codePoint);
        }
        else if (ReferenceEquals(error, XmlErrorCodes.XML0008) && _allowEntityReferences)
        {
            token = new XmlToken(XmlTokenKind.EntityReference, runStart, i - runStart);
        }
        else
        {
            return Fail(input, pos, error);
        }

        pos = i + 1;
        return Scan.Token;
    }

    // Reads name characters (not checking the start character) from `from`; `incomplete` as for ScanName.
    private int ScanNameChars(ReadOnlySpan<char> input, int from, bool isFinal, out bool incomplete)
    {
        incomplete = false;
        var i = from;
        while (i < input.Length)
        {
            var c = input[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= input.Length)
                {
                    incomplete = !isFinal;
                    break;
                }

                if (_nameEdition != NameEdition.Xml10FifthEdition)
                {
                    break;
                }

                if (!char.IsLowSurrogate(input[i + 1]) || c > 0xDB7F)
                {
                    break;
                }

                i += 2;
            }
            else if (XmlNameClass.IsNameChar(_nameEdition, c))
            {
                i++;
            }
            else
            {
                break;
            }
        }

        return i;
    }

    // Production 10 and section 3.3.3 for CDATA attributes: TAB, LF, CR, and CRLF become one space each.
    private Scan ScanAttributeValue(ReadOnlySpan<char> input, ref int pos, bool isFinal, int hint, out XmlToken token)
    {
        token = default;
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        var c = input[pos];
        if (c == _quote)
        {
            pos++;
            _mode = Mode.TagBody;
            _sawSpace = false;
            token = new XmlToken(XmlTokenKind.AttributeValueEnd, 0, 0);
            return Scan.Token;
        }

        switch (c)
        {
            case '&':
                return ScanReference(input, ref pos, isFinal, hint, out token);
            case '<':
                return Fail(input, pos, XmlErrorCodes.XML0013);
            case '\r' when !_replacementText:
                return ScanLineBreak(input, ref pos, isFinal, XmlTokenKind.Reference, ' ', out token);
            case '\u0085' or '\u2028' when _xml11:
                return ScanLineBreak(input, ref pos, isFinal, XmlTokenKind.Reference, ' ', out token);
            case '\r':
            case '\n':
            case '\t':
                pos++;
                token = XmlToken.Inline(XmlTokenKind.Reference, ' ');
                return Scan.Token;
            default:
                return ScanAttributeText(input, ref pos, isFinal, out token);
        }
    }

    private Scan ScanAttributeText(ReadOnlySpan<char> input, ref int pos, bool isFinal, out XmlToken token)
    {
        token = default;
        var offset = input.Slice(pos).IndexOfAny(AttributeStopsOf(_quote));
        var end = offset < 0 ? input.Length : pos + offset;
        if (offset < 0 && !isFinal && char.IsHighSurrogate(input[end - 1]))
        {
            end--;
        }

        if (end == pos)
        {
            return Scan.NeedMore;
        }

        var bad = IndexOfIllegal(input.Slice(pos, end - pos));
        if (bad == 0)
        {
            return Fail(input, pos, XmlErrorCodes.XML0002);
        }

        if (bad > 0)
        {
            end = pos + bad;
        }

        end = CapRun(input, pos, end);
        token = new XmlToken(XmlTokenKind.Text, pos, end - pos);
        pos = end;
        return Scan.Token;
    }
}
