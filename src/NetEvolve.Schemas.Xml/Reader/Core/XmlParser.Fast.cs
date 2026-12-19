namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Position;

/// <summary>
/// The fused fast loop of the parser (#2457, slice 1): it reads the most common constructs of content straight from the span
/// and calls the handlers that <see cref="Handle{TSink}"/> calls for their coarse tokens, without a tokenizer step per token.
/// </summary>
/// <remarks>
/// The fall-back contract: the loop takes a construct only when it is complete inside the span, lexically well formed, and
/// far from every limit that the tokenizer checks (document, start tag, name length, text length), and then leaves exactly
/// the state that the token path leaves after the same coarse token (position, token start, event position). Anything else
/// it leaves unconsumed for the token path, which stays the reference: it raises no lexical or limit error itself, keeps no
/// resume state, and never asks for more data. Errors that the handlers raise (depth, node count, end tag mismatch, name
/// table) come from the same code with the same position as on the token path. Taken: a run of ASCII text that ends at
/// <c>&lt;</c>, <c>&amp;</c>, LF, or CR; a LF; <c>&lt;name&gt;</c> and <c>&lt;/name&gt;</c> with an ASCII name. Left to the
/// token path: attributes, references, CR, <c>]</c>, characters that are not ASCII, comments, processing instructions,
/// CDATA, the prolog and the epilog, entity frames, XML 1.1, and every construct that touches the end of the span.
/// </remarks>
internal sealed partial class XmlParser
{
    private const byte TextChar = 1;
    private const byte NameStartChar = 2;
    private const byte NameChar = 4;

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
            1,
            1,
            1,
            1,
            1,
            1,
            0,
            1,
            1,
            1,
            1,
            1,
            1,
            5,
            5,
            1,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            7,
            1,
            0,
            1,
            1,
            1,
            1,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            1,
            1,
            0,
            1,
            7,
            1,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            7,
            1,
            1,
            1,
            1,
            1,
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

                if (n >= horizon || span[n] != '>' || n - nameStart > maxName || (!isEnd && n + 1 - start > maxTag))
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

    // Leaves the state of the token path after the coarse token of a construct that began at `position`: the tokenizer
    // position moves past it, and the token start and the event position are where it began, before the handlers run,
    // because a sink may read them during its callback.
    private void Consume(XmlPosition position, int line, int column, long offset)
    {
        _tokenizer.SkipToken(line, column, offset, position);
        EventPosition = position;
    }
}
