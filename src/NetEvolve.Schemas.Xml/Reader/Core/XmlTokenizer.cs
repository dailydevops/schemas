namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Position;
using NetEvolve.Schemas.Xml.Reader.Declaration;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The lexical, resumable tokenizer over character spans (design #108, AP1 to AP4): XML 1.0 (Fifth Edition) productions
/// 14 to 21 and 39 to 44 and the XML declaration. It owns no buffer, no element stack, and no names; it counts the characters it consumes against the document and
/// start tag limits, and cuts a run of text at what the caller says is left of its own budgets.
/// </summary>
/// <remarks>
/// An incomplete atomic token consumes nothing and returns <see cref="XmlTokenStatus.NeedMoreData"/> with <c>consumed</c>
/// at its start; the caller re-presents that tail followed by more data. A pending token carries a scan-resume hint, so
/// names, references, comments, and processing instructions are scanned in linear total work however the input is chunked.
/// The tokens before a malformed construct, the first error code, and the position of that error do not depend on the chunking:
/// a run of characters before an invalid character is a token of its own, and white space at the start is held until it is known
/// whether an XML declaration follows (XML0007), up to <see cref="XmlReaderLimits.MaxXmlDeclarationLength"/> characters. A resource
/// limit error is at the character that crosses the limit (a surrogate pair is one character, reported at its high half), after the
/// characters before it: a run is cut so that this character is a token of its own, the error of an earlier character wins, and on the
/// same character the document limit comes before the start tag limit; start tag characters count from the opening bracket.
/// Limitations: the document type declaration (only with a handler) is rescanned only after the pending tail has doubled
/// (feeder rule of AP2 without a hint, because the subset scanner is XML-14).
/// The tokenizer trusts the caller to re-present the same tail, so it stays internal. Not thread-safe.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal partial struct XmlTokenizer
{
    private enum Mode : byte
    {
        Content,
        TagBody,
        AfterAttributeName,
        BeforeAttributeValue,
        AttributeValue,
        EndTagClose,
        CData,
    }

    private enum Scan : byte
    {
        Token,
        Continue,
        NeedMore,
        End,
        Error,
    }

    private readonly XmlReaderLimits _limits;
    private readonly bool _allowDoctype;
    private readonly bool _allowEntityReferences;
    private bool _replacementText;
    private Mode _mode;
    private bool _sawSpace;
    private bool _bomPending;
    private bool _atStart;
    private char _quote;
    private int _hint;
    private int _hintData;
    private int _doctypeRetry;
    private int _failOffset;
    private XmlErrorCode? _failCode;
    private int _origin;
    private int _constructStart;
    private int _line;
    private int _column;
    private readonly bool _allowXml11Declaration;
    private bool _xml11;
    private readonly NameEdition _nameEdition;
    private readonly bool _coarse;
    private long _offset;
    private bool _afterCr;
    private long _scanned;
    private int _tagCharacters;
    private bool _tagAtStart;
    private long _runRemaining;
    private XmlPosition _tokenPosition;
    private XmlDiagnostic? _diagnostic;
    private XmlDoctypeParts _doctype;

    /// <summary>Initializes a new instance of the <see cref="XmlTokenizer"/> struct.</summary>
    /// <param name="limits">The limits.</param>
    /// <param name="allowDoctype">Whether a document type declaration is scanned (a handler is installed) or rejected.</param>
    /// <param name="allowEntityReferences">Whether references to other entities become tokens (an entity input stack is installed) or are rejected.</param>
    /// <param name="allowXml11Declaration">Whether the version <c>1.1</c> in the XML declaration is accepted.</param>
    /// <param name="nameEdition">The XML 1.0 edition whose name rules apply.</param>
    /// <param name="coarseTokens">Whether a construct that is complete in the input and far from every limit is returned as one token (<see cref="XmlTokenKind.Attribute"/>, <see cref="XmlTokenKind.StartTag"/>, <see cref="XmlTokenKind.EndTag"/>) instead of several fine grained tokens; the fine grained path stays the reference for everything else. Not for replacement text.</param>
    /// <param name="stripByteOrderMark">Whether a U+FEFF at the start of the characters is dropped; <see langword="false"/> for characters that a decoder produced after it consumed the byte order mark, where a U+FEFF is content.</param>
    internal XmlTokenizer(
        XmlReaderLimits limits,
        bool allowDoctype,
        bool allowEntityReferences,
        bool allowXml11Declaration = false,
        bool coarseTokens = false,
        NameEdition nameEdition = NameEdition.Xml10FifthEdition,
        bool stripByteOrderMark = true
    )
    {
        _coarse = coarseTokens;
        _nameEdition = nameEdition;
        _allowXml11Declaration = allowXml11Declaration;
        _xml11 = false;
        _limits = limits;
        _allowDoctype = allowDoctype;
        _allowEntityReferences = allowEntityReferences;
        _replacementText = false;
        _mode = Mode.Content;
        _sawSpace = false;
        _bomPending = stripByteOrderMark;
        _atStart = true;
        _quote = '\0';
        _hint = 0;
        _hintData = 0;
        _doctypeRetry = 0;
        _failOffset = 0;
        _failCode = null;
        _origin = 0;
        _constructStart = 0;
        _line = 0;
        _column = 0;
        _offset = 0;
        _afterCr = false;
        _scanned = 0;
        _tagCharacters = 0;
        _tagAtStart = false;
        _runRemaining = long.MaxValue;
        _tokenPosition = default;
        _diagnostic = null;
        _doctype = default;
    }

    /// <summary>Creates a tokenizer for the replacement text of an entity (production 43): content from its first character.</summary>
    /// <param name="limits">The limits.</param>
    /// <param name="nameEdition">The XML 1.0 edition whose name rules apply.</param>
    /// <returns>A tokenizer that expects neither a byte order mark nor an XML declaration, rejects a document type declaration, turns references to other entities into tokens, and reads every CR and LF as a character of its own (line ends were normalized when the entity value was declared, section 4.5).</returns>
    internal static XmlTokenizer ForReplacementText(
        XmlReaderLimits limits,
        NameEdition nameEdition = NameEdition.Xml10FifthEdition
    )
    {
        ArgumentNullException.ThrowIfNull(limits);

        return new XmlTokenizer(limits, false, true, nameEdition: nameEdition)
        {
            _bomPending = false,
            _atStart = false,
            _replacementText = true,
        };
    }

    /// <summary>Gets the position of the next unconsumed character; a leading byte order mark is not counted.</summary>
    internal readonly XmlPosition Position => new(_line + 1, _column + 1, _offset);

    /// <summary>Gets the position where the construct of the last token began.</summary>
    internal readonly XmlPosition TokenPosition => _tokenPosition;

    /// <summary>Gets the error, valid when the status was <see cref="XmlTokenStatus.Error"/>.</summary>
    internal readonly XmlDiagnostic? Diagnostic => _diagnostic;

    /// <summary>Gets the parts of the last <see cref="XmlTokenKind.Doctype"/> token, relative to the span of that call.</summary>
    internal readonly XmlDoctypeParts LastDoctype => _doctype;

    /// <summary>Gets the number of characters examined by comment and processing instruction scans, the test oracle for linear rescan cost.</summary>
    internal readonly long ScannedCharacters => _scanned;

    /// <summary>Gets a value indicating whether the XML declaration of the document declared version 1.1; chosen once, when the declaration token is produced. A document without a declaration is XML 1.0.</summary>
    internal readonly bool IsXml11 => _xml11;

    /// <summary>
    /// Gets a value indicating whether the fast loop of the parser (#2457) may read content from this state without the
    /// tokenizer: coarse tokens, content mode, no resume hint, past the start and the byte order mark, XML 1.0, not replacement
    /// text, no pending carriage return, no error.
    /// </summary>
    internal readonly bool AcceptsFastRun =>
        _coarse
        && _mode == Mode.Content
        && _hint == 0
        && _hintData == 0
        && !_atStart
        && !_bomPending
        && !_xml11
        && !_replacementText
        && !_afterCr
        && _diagnostic is null;

    /// <summary>Gets the zero-based line of the next unconsumed character.</summary>
    internal readonly int Line => _line;

    /// <summary>Gets the zero-based column of the next unconsumed character.</summary>
    internal readonly int Column => _column;

    /// <summary>Gets the character offset of the next unconsumed character.</summary>
    internal readonly long Offset => _offset;

    /// <summary>
    /// Leaves the state that <see cref="Next"/> leaves after the coarse token of a construct that the fast loop of the parser
    /// consumed: the position after it and the position where it began. The other fields such a token touches are either
    /// unchanged by it or set again at the start of the next call.
    /// </summary>
    /// <param name="line">The zero-based line after the construct.</param>
    /// <param name="column">The zero-based column after the construct.</param>
    /// <param name="offset">The character offset after the construct.</param>
    /// <param name="tokenPosition">The position where the construct began.</param>
    internal void SkipToken(int line, int column, long offset, XmlPosition tokenPosition)
    {
        _line = line;
        _column = column;
        _offset = offset;
        _tokenPosition = tokenPosition;
    }

    // Between the opening bracket of a start tag and its closing one.
    private readonly bool InTag =>
        _mode is Mode.TagBody or Mode.AfterAttributeName or Mode.BeforeAttributeValue or Mode.AttributeValue;

    /// <summary>Sets how many more characters the next run of text, CDATA content, or attribute value may take before a limit that the caller keeps is crossed; unlimited until set.</summary>
    /// <param name="remaining">The characters left in that budget; a longer run is cut so that the character that crosses the limit is a token of its own.</param>
    internal void LimitRun(long remaining) => _runRemaining = remaining;

    /// <summary>Produces the next token.</summary>
    /// <param name="input">The unconsumed tail followed by new data; <paramref name="consumed"/> is relative to it.</param>
    /// <param name="isFinal">Whether no more data follows.</param>
    /// <param name="token">The token, valid when the status is <see cref="XmlTokenStatus.Token"/>; its slices are relative to <paramref name="input"/>.</param>
    /// <param name="consumed">The number of characters to drop before the next call.</param>
    /// <returns>The status.</returns>
    internal XmlTokenStatus Next(ReadOnlySpan<char> input, bool isFinal, out XmlToken token, out int consumed)
    {
        token = default;
        consumed = 0;
        if (_diagnostic is not null)
        {
            return XmlTokenStatus.Error;
        }

        _origin = 0;
        if (_bomPending && !input.IsEmpty)
        {
            _bomPending = false;
            if (input[0] == '﻿')
            {
                _origin = 1;
            }
        }

        _tagAtStart = InTag;
        var pos = _origin;
        var hint = _hint;
        var hintData = _hintData;
        _hint = 0;
        _hintData = 0;
        var result = Scan.Continue;
        while (result == Scan.Continue)
        {
            var first = pos == _origin;
            result = Step(input, ref pos, isFinal, first ? hint : 0, first ? hintData : 0, out token);
        }

        if (result == Scan.Error)
        {
            return XmlTokenStatus.Error;
        }

        if (
            !ChargeLimits(
                input,
                pos,
                result == Scan.Token && token.Kind is XmlTokenKind.StartTagName or XmlTokenKind.StartTag
            )
        )
        {
            return XmlTokenStatus.Error;
        }

        if (result == Scan.Token)
        {
            _tokenPosition = PositionAt(input, _constructStart);
            _atStart = false;
        }
        else if (pos > _origin)
        {
            _atStart = false;
        }

        Advance(input.Slice(_origin, pos - _origin));
        consumed = pos;
        return result switch
        {
            Scan.Token => XmlTokenStatus.Token,
            Scan.End => XmlTokenStatus.End,
            _ => XmlTokenStatus.NeedMoreData,
        };
    }

    // The characters consumed by this call must fit the document and start tag limits; if not, the error is at the character
    // that crossed the limit, not at the end of the token.
    private bool ChargeLimits(ReadOnlySpan<char> input, int end, bool startsTag)
    {
        if (TryCrossLimit(input, end, startsTag, out var crossing))
        {
            _diagnostic = crossing;
            return false;
        }

        if (InTag)
        {
            _tagCharacters = _tagAtStart ? _tagCharacters + end - _origin : end - _constructStart;
        }

        return true;
    }

    private Scan Step(ReadOnlySpan<char> input, ref int pos, bool isFinal, int hint, int hintData, out XmlToken token)
    {
        token = default;
        _constructStart = pos;
        if (_atStart)
        {
            var declaration = ScanDeclaration(input, ref pos, isFinal, out token);
            if (declaration is not null)
            {
                return declaration.Value;
            }
        }

        switch (_mode)
        {
            case Mode.Content:
                return ScanContent(input, ref pos, isFinal, hint, hintData, out token);
            case Mode.TagBody:
                return ScanTagBody(input, ref pos, isFinal, hint, out token);
            case Mode.AfterAttributeName:
                return ScanAfterAttributeName(input, ref pos, isFinal);
            case Mode.BeforeAttributeValue:
                return ScanBeforeAttributeValue(input, ref pos, isFinal);
            case Mode.AttributeValue:
                return ScanAttributeValue(input, ref pos, isFinal, hint, out token);
            case Mode.EndTagClose:
                return ScanEndTagClose(input, ref pos, isFinal, out token);
            default:
                return ScanCData(input, ref pos, isFinal, out token);
        }
    }

    private Scan ScanContent(
        ReadOnlySpan<char> input,
        ref int pos,
        bool isFinal,
        int hint,
        int hintData,
        out XmlToken token
    )
    {
        token = default;
        if (pos >= input.Length)
        {
            return isFinal ? Scan.End : Scan.NeedMore;
        }

        switch (input[pos])
        {
            case '<':
                return ScanMarkup(input, ref pos, isFinal, hint, hintData, out token);
            case '&':
                return ScanReference(input, ref pos, isFinal, hint, out token);
            case '\r':
            case '\n':
                return ScanLineBreak(input, ref pos, isFinal, XmlTokenKind.LineBreak, '\n', out token);
            case '\u0085' or '\u2028' when _xml11:
                return ScanLineBreak(input, ref pos, isFinal, XmlTokenKind.LineBreak, '\n', out token);
            default:
                return ScanCharData(input, ref pos, isFinal, false, out token);
        }
    }

    private Scan ScanTagBody(ReadOnlySpan<char> input, ref int pos, bool isFinal, int hint, out XmlToken token)
    {
        token = default;
        pos = SkipSpace(input, pos, ref _sawSpace);
        _constructStart = pos;
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        var c = input[pos];
        if (c is '>' or '/')
        {
            return ScanTagEnd(input, ref pos, isFinal, out token);
        }

        if (!_sawSpace)
        {
            return Fail(input, pos, XmlErrorCodes.XML0011);
        }

        var end = ScanName(input, pos, pos + hint, isFinal, out var incomplete);
        if (end - pos > _limits.MaxNameLength)
        {
            return Fail(input, pos, XmlErrorCodes.XML1105);
        }

        if (incomplete || end >= input.Length)
        {
            _hint = end - pos;
            return Pending(input, isFinal);
        }

        if (end == pos)
        {
            return Fail(input, pos, XmlErrorCodes.XML0011);
        }

        if (_coarse && TryScanAttribute(input, pos, end, out token))
        {
            pos = token.Start2 + token.Length2 + 1;
            _mode = Mode.TagBody;
            _sawSpace = false;
            return Scan.Token;
        }

        token = new XmlToken(XmlTokenKind.AttributeName, pos, end - pos);
        pos = end;
        _mode = Mode.AfterAttributeName;
        return Scan.Token;
    }

    // The common attribute `name="value"` (no white space around the equals sign, no reference or line break in the value, the
    // closing quote in the input) as one token, when neither the document nor the start tag limit can be crossed inside it: the
    // fine grained path reports every limit error at the exact character.
    private readonly bool TryScanAttribute(ReadOnlySpan<char> input, int nameStart, int nameEnd, out XmlToken token)
    {
        token = default;
        if (!_tagAtStart || nameEnd + 1 >= input.Length || input[nameEnd] != '=')
        {
            return false;
        }

        var quote = input[nameEnd + 1];
        if (quote is not ('"' or '\''))
        {
            return false;
        }

        var valueStart = nameEnd + 2;
        var length = input.Slice(valueStart).IndexOfAny(AttributeStopsOf(quote));
        if (
            length < 0
            || input[valueStart + length] != quote
            || length > _limits.MaxAttributeValueLength
            || !FitsLimits(
                valueStart + length + 1 - _origin,
                _limits.MaxStartTagCharacters - _tagCharacters,
                valueStart + length + 1 - _origin
            )
            || IndexOfIllegal(input.Slice(valueStart, length)) >= 0
        )
        {
            return false;
        }

        token = new XmlToken(XmlTokenKind.Attribute, nameStart, nameEnd - nameStart, valueStart, length);
        return true;
    }

    // Whether `consumed` characters of this call stay within the document limit and the given start tag room.
    private readonly bool FitsLimits(int consumed, long tagRoom, int tagUsed) =>
        consumed <= _limits.MaxDocumentCharacters - _offset && tagUsed <= tagRoom;

    // The end of a start tag: '>' or '/>' (production 40 and 44).
    private Scan ScanTagEnd(ReadOnlySpan<char> input, ref int pos, bool isFinal, out XmlToken token)
    {
        token = default;
        var isEmpty = input[pos] == '/';
        if (isEmpty)
        {
            if (pos + 1 >= input.Length)
            {
                return Pending(input, isFinal);
            }

            if (input[pos + 1] != '>')
            {
                return Fail(input, pos, XmlErrorCodes.XML0011);
            }

            pos++;
        }

        pos++;
        _mode = Mode.Content;
        token = new XmlToken(isEmpty ? XmlTokenKind.EmptyTagEnd : XmlTokenKind.StartTagEnd, 0, 0);
        return Scan.Token;
    }

    private Scan ScanAfterAttributeName(ReadOnlySpan<char> input, ref int pos, bool isFinal)
    {
        var ignored = false;
        pos = SkipSpace(input, pos, ref ignored);
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        if (input[pos] != '=')
        {
            return Fail(input, pos, XmlErrorCodes.XML0011);
        }

        pos++;
        _mode = Mode.BeforeAttributeValue;
        return Scan.Continue;
    }

    private Scan ScanBeforeAttributeValue(ReadOnlySpan<char> input, ref int pos, bool isFinal)
    {
        var ignored = false;
        pos = SkipSpace(input, pos, ref ignored);
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        var c = input[pos];
        if (c is not ('"' or '\''))
        {
            return Fail(input, pos, XmlErrorCodes.XML0011);
        }

        _quote = c;
        pos++;
        _mode = Mode.AttributeValue;
        return Scan.Continue;
    }

    private Scan ScanEndTagClose(ReadOnlySpan<char> input, ref int pos, bool isFinal, out XmlToken token)
    {
        token = default;
        var ignored = false;
        pos = SkipSpace(input, pos, ref ignored);
        _constructStart = pos;
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        if (input[pos] != '>')
        {
            return Fail(input, pos, XmlErrorCodes.XML0011);
        }

        pos++;
        _mode = Mode.Content;
        token = new XmlToken(XmlTokenKind.EndTagEnd, 0, 0);
        return Scan.Token;
    }

    private Scan ScanCData(ReadOnlySpan<char> input, ref int pos, bool isFinal, out XmlToken token)
    {
        token = default;
        if (pos >= input.Length)
        {
            return Pending(input, isFinal);
        }

        return input[pos] is '\r' or '\n' || IsLineEnd11(input[pos])
            ? ScanLineBreak(input, ref pos, isFinal, XmlTokenKind.CData, '\n', out token)
            : ScanCharData(input, ref pos, isFinal, true, out token);
    }

    // The end of the input inside a construct: more data, or the fatal XML0001 for final input.
    private Scan Pending(ReadOnlySpan<char> input, bool isFinal) =>
        isFinal ? Fail(input, input.Length, XmlErrorCodes.XML0001) : Scan.NeedMore;

    private Scan Fail(ReadOnlySpan<char> input, int offset, XmlErrorCode code)
    {
        // A limit crossed before the offending character is the first error, as when the characters arrive one at a time.
        _diagnostic = TryCrossLimit(input, offset, false, out var crossing)
            ? crossing
            : new XmlDiagnostic(code, PositionAt(input, offset));
        return Scan.Error;
    }

    // Whether the characters consumed up to `end` (the characters of this call before it) go past the document limit or, inside a
    // start tag, the start tag limit. The error is at the first character that does not fit, the document limit first on a tie; a
    // surrogate pair is one character, so the error is at its high half. The tokenizer of replacement text has no document limit.
    private readonly bool TryCrossLimit(ReadOnlySpan<char> input, int end, bool startsTag, out XmlDiagnostic? crossing)
    {
        var index = -1;
        var code = XmlErrorCodes.XML1101;
        var consumed = Math.Max(end, _origin) - _origin;
        if (!_replacementText && consumed > _limits.MaxDocumentCharacters - _offset)
        {
            index = _origin + (int)(_limits.MaxDocumentCharacters - _offset);
        }

        var tagFrom = _tagAtStart ? _origin : (startsTag ? _constructStart : -1);
        if (tagFrom >= 0)
        {
            var room = _limits.MaxStartTagCharacters - (_tagAtStart ? _tagCharacters : 0);
            if (Math.Max(end, tagFrom) - tagFrom > room && (index < 0 || tagFrom + room < index))
            {
                index = tagFrom + room;
                code = XmlErrorCodes.XML1113;
            }
        }

        if (index < 0)
        {
            crossing = null;
            return false;
        }

        if (
            index > _origin
            && index < input.Length
            && char.IsLowSurrogate(input[index])
            && char.IsHighSurrogate(input[index - 1])
        )
        {
            index--;
        }

        crossing = new XmlDiagnostic(code, PositionAt(input, index));
        return true;
    }

    // Cuts a run of characters that ends at `end` so that it fits what is left of the budgets, and so that the character that
    // crosses a limit is a run of its own (a surrogate pair is one character): the characters before it are reported first and
    // the error is at it, however the input is cut into chunks.
    private readonly int CapRun(ReadOnlySpan<char> input, int pos, int end)
    {
        var room = _runRemaining;
        if (!_replacementText)
        {
            room = Math.Min(room, _limits.MaxDocumentCharacters - _offset - (pos - _origin));
        }

        if (_tagAtStart)
        {
            room = Math.Min(room, _limits.MaxStartTagCharacters - _tagCharacters - (pos - _origin));
        }

        if (room >= end - pos)
        {
            return end;
        }

        var cut = pos + (int)Math.Max(room, 0);
        if (cut > pos && char.IsHighSurrogate(input[cut - 1]) && char.IsLowSurrogate(input[cut]))
        {
            cut--;
        }

        if (cut == pos)
        {
            cut =
                char.IsHighSurrogate(input[pos]) && pos + 1 < end && char.IsLowSurrogate(input[pos + 1])
                    ? pos + 2
                    : pos + 1;
        }

        return cut;
    }

    private readonly int SkipSpace(ReadOnlySpan<char> input, int pos, ref bool sawSpace)
    {
        while (pos < input.Length && (input[pos] is ' ' or '\t' or '\r' or '\n' || IsLineEnd11(input[pos])))
        {
            pos++;
            sawSpace = true;
        }

        return pos;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\r' or '\n';

    // The position of input[offset], counted from the start of this call (a leading byte order mark is skipped).
    private readonly XmlPosition PositionAt(ReadOnlySpan<char> input, int offset)
    {
        var line = _line;
        var column = _column;
        var charOffset = _offset;
        var afterCr = _afterCr;
        Advance(
            input.Slice(_origin, Math.Max(offset, _origin) - _origin),
            ref line,
            ref column,
            ref charOffset,
            ref afterCr,
            _xml11
        );
        return new XmlPosition(line + 1, column + 1, charOffset);
    }

    private void Advance(ReadOnlySpan<char> consumed) =>
        Advance(consumed, ref _line, ref _column, ref _offset, ref _afterCr, _xml11);

    // CRLF and a lone CR are one line break, even when a consumed span ends between the CR and the LF; the offset still
    // counts every character.
    internal static void Advance(
        ReadOnlySpan<char> text,
        ref int line,
        ref int column,
        ref long offset,
        ref bool afterCr,
        bool xml11
    )
    {
        if (xml11)
        {
            AdvanceXml11(text, ref line, ref column, ref offset, ref afterCr);
            return;
        }

        while (!text.IsEmpty)
        {
            // Bulk count a run without line breaks: only the column and the offset move, and a pending CR is settled
            // by the first character of the run (not a LF, so it cannot be skipped).
            var run = text.IndexOfAny('\r', '\n');
            if (run != 0)
            {
                var length = run < 0 ? text.Length : run;
                offset += length;
                column = (int)Math.Min((long)column + length, XmlLineTracker.MaxZeroBased);
                afterCr = false;
                text = text.Slice(length);
                continue;
            }

            var c = text[0];
            text = text.Slice(1);
            offset++;
            var skipLineFeed = afterCr && c == '\n';
            afterCr = c == '\r';
            if (skipLineFeed)
            {
                continue;
            }

            if (c is '\r' or '\n')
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
}
