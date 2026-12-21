namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Position;
using NetEvolve.Schemas.Xml.Reader.References;

/// <summary>
/// The fused fast loop of the parser (#2457, slices 1 and 2): it reads the most common constructs of content straight from the span
/// and calls the handlers that <see cref="Handle{TSink}"/> calls for their coarse tokens, without a tokenizer step per token.
/// </summary>
/// <remarks>
/// The fall-back contract: the loop takes a construct only when it is complete inside the span, lexically well formed, and
/// far from every limit that the tokenizer checks (document, start tag, name length, text length), and then leaves exactly
/// the state that the token path leaves after the same coarse token (position, token start, event position). Anything else
/// it leaves unconsumed for the token path, which stays the reference: it raises no lexical or limit error itself, keeps no
/// resume state, and never asks for more data. Errors that the handlers raise (depth, node count, end tag mismatch, name
/// table) come from the same code with the same position as on the token path. Taken: a run of ASCII text that ends at
/// <c>&lt;</c>, <c>&amp;</c>, LF, or CR; a LF; a predefined entity reference or a character reference that resolves to one
/// code point; <c>&lt;name&gt;</c> and <c>&lt;/name&gt;</c> with an ASCII name; and a start tag with attributes or <c>/&gt;</c>,
/// when it is lexically plain (see <see cref="ScanTagTail"/>). Left to the token path: white space around an equals sign or
/// before an end tag, CR, tab or LF inside a value, <c>]</c>, characters that are not ASCII, other references, comments,
/// processing instructions, CDATA, the prolog and the epilog, entity frames, and every construct that touches the end of the
/// span. XML 1.1 documents take the same constructs (#2734): the ASCII subset has the same names and line breaks in both
/// versions, a character reference is resolved with the rules of the document version, and DEL (U+007F), a restricted
/// character of version 1.1, is left to the token path in both, as are NEL, LINE SEPARATOR, and every other character that is
/// not ASCII.
/// </remarks>
internal sealed partial class XmlParser
{
    private const byte TextChar = 1;
    private const byte NameStartChar = 2;
    private const byte NameChar = 4;
    private const byte ValueChar = 8;

    // Per thread rather than per parser, so that the counter adds nothing to the size of the parser.
    [ThreadStatic]
    private static long t_fastConstructs;

    /// <summary>
    /// Gets the number of constructs that the fast loop took on the current thread, the coverage counter of the tests: they
    /// read it before and after a synchronous read.
    /// </summary>
    internal static long FastConstructsOnThread => t_fastConstructs;

    /// <summary>
    /// Gets the classes of U+0000 to U+007F for the fast loop: <see cref="TextChar"/> for a character that continues a text
    /// run, <see cref="NameStartChar"/> and <see cref="NameChar"/> as in productions 4 and 4a (equal in every name edition for
    /// ASCII). A text character is a <c>Char</c> other than <c>&lt;</c> and <c>&amp;</c> (they end the run), LF and CR (line
    /// breaks are tokens of their own), and <c>]</c> (it may start <c>]]&gt;</c>, which the token path reports).
    /// <see cref="ValueChar"/> is a <c>Char</c> that may stand in an attribute value that the coarse attribute token takes: not
    /// <c>&lt;</c>, <c>&amp;</c>, tab, LF, or CR (the quote that ends the value is compared by the loop).
    /// </summary>
    internal static ReadOnlySpan<byte> FastClasses =>
        [
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            1,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            0,
            9,
            9,
            9,
            9,
            9,
            9,
            0,
            9,
            9,
            9,
            9,
            9,
            9,
            13,
            13,
            9,
            13,
            13,
            13,
            13,
            13,
            13,
            13,
            13,
            13,
            13,
            15,
            9,
            0,
            9,
            9,
            9,
            9,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            9,
            9,
            8,
            9,
            15,
            9,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            15,
            9,
            9,
            9,
            9,
            0,
        ];

    // Takes constructs from the start of `span` while it can (see the remarks of this file) and returns the number of
    // characters taken; `failed` is set when a handler set a diagnostic, after the construct was consumed as on the token path.
    private int RunFast<TSink>(ref TSink sink, ReadOnlySpan<char> span, out bool failed)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        failed = false;
        if (!_tokenizer.AcceptsFastRun)
        {
            return 0;
        }

        var line = _tokenizer.Line;
        var offset = _tokenizer.Offset;

        // The horizon clips the span at the document limit: a construct that reaches it looks incomplete and goes to the token
        // path, which reports the limit at the exact character. Inside the horizon neither the line nor the column can reach
        // the saturation of XmlLineTracker, so plain addition gives the positions that the tokenizer computes.
        var horizon = (int)Math.Min(span.Length, Math.Max(_limits.MaxDocumentCharacters - offset, 0));
        if (
            (long)line + horizon >= XmlLineTracker.MaxZeroBased
            || (long)_tokenizer.Column + horizon >= XmlLineTracker.MaxZeroBased
        )
        {
            return 0;
        }

        var classes = FastClasses;
        var maxName = _limits.MaxNameLength;
        var maxTag = _limits.MaxStartTagCharacters;
        var lineStart = -_tokenizer.Column; // the span index of column zero of the current line
        var taken = 0;
        var i = 0;
        while (i < horizon && _phase == Phase.Content)
        {
            var start = i;
            var c = span[i];
            var n = i;
            var position = new XmlPosition(line + 1, start - lineStart + 1, offset + start);
            bool handled;
            if (c == '<')
            {
                // `<name>` or `</name>`: the coarse StartTag or EndTag token. A name that is not ASCII, white space or an
                // attribute after the name, a missing `>`, and a name or start tag over its limit go to the token path.
                n++;
                var isEnd = n < horizon && span[n] == '/';
                if (isEnd)
                {
                    n++;
                }

                var nameStart = n;
                if (n >= horizon || span[n] >= 0x80 || (classes[span[n]] & NameStartChar) == 0)
                {
                    break;
                }

                n++;
                while (n < horizon && span[n] < 0x80 && (classes[span[n]] & NameChar) != 0)
                {
                    n++;
                }

                if (n >= horizon || n - nameStart > maxName)
                {
                    break;
                }

                if (span[n] == '>')
                {
                    if (!isEnd && n + 1 - start > maxTag)
                    {
                        break;
                    }

                    i = n + 1;
                    Consume(position, line, i - lineStart, offset + i);
                    var name = span.Slice(nameStart, n - nameStart);
                    handled = isEnd
                        ? EndTagName(name, position) && EndTagEnd(ref sink)
                        : StartTag(name, position) && FinishStartTag(ref sink, false);
                }
                else if (!isEnd && ScanTagTail(span, horizon, n, start, out var tagEnd, out var isEmpty))
                {
                    // A start tag with attributes, or `<name/>`: the tokens StartTagName, Attribute, and StartTagEnd or
                    // EmptyTagEnd, taken once the whole tag is known to be well formed and within the limits.
                    i = tagEnd;
                    handled = EmitTag(
                        ref sink,
                        span,
                        start,
                        n,
                        tagEnd,
                        isEmpty,
                        position,
                        ref line,
                        ref lineStart,
                        offset,
                        out var tokens
                    );
                    taken += tokens - 1;
                }
                else
                {
                    break;
                }
            }
            else if (c == '&')
            {
                // The Reference token: a predefined entity or a character reference that the token path resolves to one code
                // point, complete inside the horizon; every other reference goes to the token path.
                if (!TryReference(span, i, horizon, out var referenceEnd, out var codePoint))
                {
                    break;
                }

                i = referenceEnd;
                Consume(position, line, i - lineStart, offset + i);
                handled = EmitText(ref sink, Resolved(codePoint), XmlTextKind.Reference, false, position);
            }
            else if (c == '\n')
            {
                // The LineBreak token of a LF; CR, alone or before a LF, goes to the token path.
                i++;
                line++;
                lineStart = i;
                Consume(position, line, 0, offset + i);
                _inline[0] = '\n';
                handled = EmitText(
                    ref sink,
                    new ReadOnlySpan<char>(_inline, 0, 1),
                    XmlTextKind.LineBreak,
                    true,
                    position
                );
            }
            else
            {
                // A Text token: the run must end inside the horizon at the character where the token path ends it, and fit
                // what is left of the text length budget, so the token path would not cut it. A run that ends at a character
                // that is not ASCII, at `]`, or at a character that is not allowed goes to the token path.
                while (n < horizon && span[n] < 0x80 && (classes[span[n]] & TextChar) != 0)
                {
                    n++;
                }

                if (
                    n == start
                    || n >= horizon
                    || span[n] is not ('<' or '&' or '\n' or '\r')
                    || n - start > _text.Limit - _text.Used
                )
                {
                    break;
                }

                i = n;
                Consume(position, line, i - lineStart, offset + i);
                handled = EmitText(ref sink, span.Slice(start, n - start), XmlTextKind.Text, true, position);
            }

            taken++;
            if (!handled)
            {
                failed = true;
                break;
            }
        }

        if (taken > 0)
        {
            t_fastConstructs += taken;
        }

        return i;
    }

    // Whether the reference at `i` (an ampersand) is, up to its semicolon, complete inside `horizon`, short, ASCII, and one that
    // the token path resolves to a code point: a predefined entity or a character reference to a legal character.
    private bool TryReference(ReadOnlySpan<char> span, int i, int horizon, out int end, out int codePoint)
    {
        end = 0;
        codePoint = 0;
        var classes = FastClasses;
        var j = i + 1;
        var last = Math.Min(horizon, i + 12);
        while (j < last && span[j] < 0x80 && (span[j] == '#' || (classes[span[j]] & NameChar) != 0))
        {
            j++;
        }

        if (j >= horizon || span[j] != ';' || j - i - 1 > _limits.MaxNameLength)
        {
            return false;
        }

        end = j + 1;
        return XmlReferenceResolver.TryParseReference(
            span.Slice(i, end - i),
            out _,
            out codePoint,
            xml11: _tokenizer.IsXml11
        )
            is null;
    }

    // The characters of a resolved reference, in the inline buffer of the parser.
    private ReadOnlySpan<char> Resolved(int codePoint)
    {
        if (codePoint <= 0xFFFF)
        {
            _inline[0] = (char)codePoint;
            return new ReadOnlySpan<char>(_inline, 0, 1);
        }

        _inline[0] = (char)(0xD800 + ((codePoint - 0x10000) >> 10));
        _inline[1] = (char)(0xDC00 + ((codePoint - 0x10000) & 0x3FF));
        return new ReadOnlySpan<char>(_inline, 0, 2);
    }

    // Whether the start tag that began at `start` and whose name ends at `i` is, from there to its closing bracket, a run of
    // attributes `name="value"` or `name='value'` (no white space around the equals sign, a value of ASCII characters without
    // references, tab, or CR) separated by white space of space, tab, and LF, ending with `>` or `/>`, complete inside the
    // horizon, with every name, value, and the whole tag within its limit. Nothing else is taken, so the handlers never see a
    // tag that the token path would report an error for or split differently.
    private bool ScanTagTail(ReadOnlySpan<char> span, int horizon, int i, int start, out int end, out bool isEmpty)
    {
        end = 0;
        isEmpty = false;
        var classes = FastClasses;
        var maxName = _limits.MaxNameLength;
        var maxValue = _limits.MaxAttributeValueLength;
        while (true)
        {
            var spaced = false;
            while (i < horizon && span[i] is ' ' or '\t' or '\n')
            {
                i++;
                spaced = true;
            }

            if (i >= horizon)
            {
                return false;
            }

            var c = span[i];
            if (c == '>')
            {
                end = i + 1;
                return end - start <= _limits.MaxStartTagCharacters;
            }

            if (c == '/')
            {
                isEmpty = true;
                end = i + 2;
                return i + 1 < horizon && span[i + 1] == '>' && end - start <= _limits.MaxStartTagCharacters;
            }

            if (!spaced || c >= 0x80 || (classes[c] & NameStartChar) == 0)
            {
                return false;
            }

            var nameStart = i++;
            while (i < horizon && span[i] < 0x80 && (classes[span[i]] & NameChar) != 0)
            {
                i++;
            }

            if (i + 2 >= horizon || i - nameStart > maxName || span[i] != '=' || span[i + 1] is not ('"' or '\''))
            {
                return false;
            }

            var quote = span[i + 1];
            var valueStart = i += 2;
            var adjust = 0; // resolved length minus raw length of the references in the value
            while (true)
            {
                while (i < horizon && span[i] < 0x80 && (classes[span[i]] & ValueChar) != 0 && span[i] != quote)
                {
                    i++;
                }

                if (i >= horizon || span[i] != '&')
                {
                    break;
                }

                if (!TryReference(span, i, horizon, out var referenceEnd, out var codePoint))
                {
                    return false;
                }

                adjust += (codePoint > 0xFFFF ? 2 : 1) - (referenceEnd - i);
                i = referenceEnd;
            }

            if (i >= horizon || span[i] != quote || i - valueStart + adjust > maxValue)
            {
                return false;
            }

            i++;
        }
    }

    // Hands the handlers of a start tag that ScanTagTail accepted the same calls, in the same order and with the same
    // positions, as its coarse tokens give: the name, then each attribute with its value, then the end of the tag. The
    // tokenizer state is moved past each token before its handler runs, so a handler error leaves what the token path leaves.
    private bool EmitTag<TSink>(
        ref TSink sink,
        ReadOnlySpan<char> span,
        int start,
        int nameEnd,
        int end,
        bool isEmpty,
        XmlPosition position,
        ref int line,
        ref int lineStart,
        long offset,
        out int tokens
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        tokens = 1;
        Consume(position, line, nameEnd - lineStart, offset + nameEnd);
        if (!StartTag(span.Slice(start + 1, nameEnd - start - 1), position))
        {
            return false;
        }

        var classes = FastClasses;
        var i = nameEnd;
        while (true)
        {
            while (span[i] is ' ' or '\t' or '\n')
            {
                if (span[i++] == '\n')
                {
                    line++;
                    lineStart = i;
                }
            }

            if (span[i] is '>' or '/')
            {
                break;
            }

            var attributePosition = new XmlPosition(line + 1, i - lineStart + 1, offset + i);
            var nameStart = i;
            while ((classes[span[i]] & NameChar) != 0)
            {
                i++;
            }

            var nameLength = i - nameStart;
            var quote = span[i + 1];
            var valueStart = i += 2;
            while (span[i] != quote)
            {
                i++;
            }

            var valueLength = i - valueStart;
            var name = span.Slice(nameStart, nameLength);
            i++;
            tokens++;
            if (span.Slice(valueStart, valueLength).IndexOf('&') >= 0)
            {
                // A value with references is the name, then a token per run of text and per reference, then the end of the
                // value: the name is consumed alone, and no piece can fail (ScanTagTail checked the length of the value).
                Consume(attributePosition, line, nameStart + nameLength - lineStart, offset + nameStart + nameLength);
                if (!AttributeName(name, attributePosition))
                {
                    return false;
                }

                tokens++;
                for (var j = valueStart; j < valueStart + valueLength; tokens++)
                {
                    var piece = span.Slice(j, valueStart + valueLength - j);
                    var length = piece[0] == '&' ? 0 : piece.IndexOf('&');
                    if (length == 0)
                    {
                        _ = TryReference(span, j, valueStart + valueLength, out var referenceEnd, out var codePoint);
                        _ = AppendValue(Resolved(codePoint), attributePosition);
                        j = referenceEnd;
                    }
                    else
                    {
                        length = length < 0 ? piece.Length : length;
                        _ = AppendValue(piece.Slice(0, length), attributePosition);
                        j += length;
                    }
                }

                continue;
            }

            Consume(attributePosition, line, i - lineStart, offset + i);
            if (
                !AttributeName(name, attributePosition)
                || (valueLength != 0 && !AppendValue(span.Slice(valueStart, valueLength), attributePosition))
            )
            {
                return false;
            }
        }

        tokens++;
        Consume(new XmlPosition(line + 1, i - lineStart + 1, offset + i), line, end - lineStart, offset + end);
        return FinishStartTag(ref sink, isEmpty);
    }

    // Leaves the state of the token path after the coarse token of a construct that began at `position`: the tokenizer
    // position moves past it, and the token start and the event position are where it began, before the handlers run,
    // because a sink may read them during its callback.
    private void Consume(XmlPosition position, int line, int column, long offset)
    {
        _tokenizer.SkipToken(line, column, offset, position);
        EventPosition = position;
    }
}
