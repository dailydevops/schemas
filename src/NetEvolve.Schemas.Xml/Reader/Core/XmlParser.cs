namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Limits;
using NetEvolve.Schemas.Xml.Namespaces;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The resumable push parser (design #108, AP3 and AP9): it drives <see cref="XmlTokenizer"/> over the pending input, owns
/// the open-element stack, the phase (prolog, content, epilog), the buffered start tag, and the limits, calls
/// <see cref="XmlNamespaceScope"/>, and pushes events into the sink.
/// </summary>
/// <remarks>
/// Input arrives through <see cref="Feed"/>; <see cref="Pump{TSink}"/> consumes it and returns
/// <see cref="XmlReadStatus.NeedMoreData"/> after keeping the unconsumed tail. A chunk is used in place until a tail has to be
/// kept. An entity reference that the entity input stack accepts is read as a frame over the outer input: content frames
/// run the tokenizer over the replacement text (balanced, no construct spans the frame end), attribute value frames are
/// walked by section 3.3.3, and frame characters never advance the outer position. The frame of an external parsed entity
/// is refilled chunk by chunk from the text source that the stack hands out, so the entity is never buffered completely
/// (only the unconsumed tail of an open construct is kept), and the source is disposed when the frame ends, on every error,
/// and when the parser is disposed. The replacement text is read without
/// line end normalization, because the entity input stack hands it out with its line ends already normalized (section
/// 4.5): a carriage return in it came from a character reference and stays one. Limitations: the document type
/// declaration is rejected with <c>XML2001</c> unless a doctype handler is installed (deviation from XML 1.0 section 5.1);
/// a reference to another entity is <c>XML0008</c> without an entity input stack; a diagnostic inside a frame carries the
/// outer reference position, the frame depth (<see cref="XmlDiagnostic.EntityDepth"/>), and the name of the innermost entity (<see cref="XmlDiagnostic.InnermostEntityName"/>, #646); white space
/// outside the root element is not reported; <c>MaxNodeCount</c> counts elements, attributes, comments, processing instructions, and coalesced text runs (not namespace declarations); an unclosed
/// element at the end of the input is <c>XML0001</c> and a missing root is <c>XML0012</c>; the events before an error, the
/// code, and the position of the diagnostic do not depend on the chunking (#598, and #655 for the resource limits: the error is at the
/// character that crosses the limit, after the characters before it), but <see cref="Position"/> after an error
/// ends at the last consumed token and follows its boundaries. An exception thrown by a sink propagates and leaves the
/// parser unusable. A doctype handler that also implements <see cref="IXmlAttributeDeclarations"/> makes the parser apply the
/// attribute definitions of the document type declaration when a start tag is complete (XML-16): it normalizes the values by
/// their declared types, adds the defaulted attributes before the namespace layer runs, and offers the declaration facts of
/// every attribute to a sink of a reference type that implements <see cref="IXmlAttributeInfoSink"/>, or to a struct sink wrapped in <see cref="XmlAttributeInfoStructSink{TSink}"/>. Not thread-safe.
/// </remarks>
internal sealed partial class XmlParser : IXmlReader, IDisposable
{
    private enum Phase : byte
    {
        Start,
        Prolog,
        Content,
        Epilog,
        Done,
    }

    private readonly XmlReaderLimits _limits;
    private readonly IXmlDoctypeHandler? _doctypeHandler;
    private readonly IXmlAttributeDeclarations? _attributeDeclarations;
    private readonly IXmlEntityInputStack? _entityStack;
    private readonly bool _xmlId;
    private readonly NameEdition _nameEdition;
    private readonly char[] _inline = new char[2];
    private XmlTokenizer _tokenizer;
    private PooledBuffer<char>? _carry;
    private PooledBuffer<char>? _spare;
    private PooledBuffer<char>? _scratch;
    private ReadOnlyMemory<char> _chunk;
    private bool _isFinal;
    private Phase _phase;
    private XmlDiagnostic? _diagnostic;
    private XmlNameTable? _names;
    private XmlNamespaceScope? _scope;
    private XmlBudget _nodes;
    private XmlBudget _text;
    private bool _textOpen;
    private bool _doctypeSeen;
    private List<(string Name, XmlPosition Position)>? _skipped;

    /// <summary>Initializes a new instance of the <see cref="XmlParser"/> class.</summary>
    /// <param name="limits">The limits.</param>
    /// <param name="doctypeHandler">The doctype seam, or <see langword="null"/> to reject a document type declaration.</param>
    /// <param name="entityStack">The entity input stack seam, or <see langword="null"/> to reject other entity references.</param>
    /// <param name="allowXml11Declaration">Whether the version <c>1.1</c> in the XML declaration is accepted.</param>
    /// <param name="xmlId">Whether an <c>xml:id</c> attribute has the ID type.</param>
    /// <param name="nameEdition">The XML 1.0 edition whose name rules apply.</param>
    /// <param name="stripByteOrderMark">Whether a U+FEFF at the start of the characters is dropped; <see langword="false"/> for characters decoded from bytes, whose decoder consumed the byte order mark.</param>
    /// <param name="referencePath">Whether the parser is held on its reference path, see <see cref="ReferencePath"/>.</param>
    internal XmlParser(
        XmlReaderLimits limits,
        IXmlDoctypeHandler? doctypeHandler = null,
        IXmlEntityInputStack? entityStack = null,
        bool allowXml11Declaration = false,
        bool xmlId = false,
        NameEdition nameEdition = NameEdition.Xml10FifthEdition,
        bool stripByteOrderMark = true,
        bool referencePath = false
    )
    {
        ReferencePath = referencePath;
        _limits = limits;
        _xmlId = xmlId;
        _nameEdition = nameEdition;
        _doctypeHandler = doctypeHandler;
        _attributeDeclarations = doctypeHandler as IXmlAttributeDeclarations;
        _entityStack = entityStack;
        _tokenizer = new XmlTokenizer(
            limits,
            doctypeHandler is not null,
            entityStack is not null,
            allowXml11Declaration,
            coarseTokens: true,
            nameEdition: nameEdition,
            stripByteOrderMark: stripByteOrderMark
        );
        _replacementTokenizer = XmlTokenizer.ForReplacementText(limits, nameEdition);
        _nodes = new XmlBudget(limits.MaxNodeCount, XmlErrorCodes.XML1108);
        _text = XmlBudget.TextLength(limits);
        InitializeTag(limits);
    }

    /// <inheritdoc />
    public XmlPosition Position => _frameCount > 0 ? _referencePosition : _tokenizer.Position;

    /// <summary>Gets the position at which the event that is being delivered began (<see cref="IXmlPositionSource"/>).</summary>
    internal XmlPosition EventPosition { get; private set; }

    /// <inheritdoc />
    public XmlPosition TokenStart => EventPosition;

    /// <inheritdoc />
    public XmlDiagnostic? Diagnostic => _diagnostic;

    /// <summary>
    /// Gets a value indicating whether the parser is held on its reference path, one tokenizer step per token (#2457).
    /// </summary>
    /// <remarks>
    /// The seam of the differential tests: with the switch off the fast loop (<c>XmlParser.Fast.cs</c>) takes the common
    /// constructs of content, and it must give the events, positions, and diagnostics that the same input gives with the switch
    /// on.
    /// </remarks>
    internal bool ReferencePath { get; }

    /// <summary>Supplies the next chunk of decoded characters; call <see cref="Pump{TSink}"/> afterwards.</summary>
    /// <param name="chunk">The characters; used in place until the next <see cref="Pump{TSink}"/> returns.</param>
    /// <param name="isFinal">Whether no more data follows.</param>
    internal void Feed(ReadOnlyMemory<char> chunk, bool isFinal)
    {
        if (_carry is { Length: > 0 } carry)
        {
            carry.Append(chunk.Span);
            _chunk = default;
        }
        else
        {
            _chunk = chunk;
        }

        _isFinal = isFinal;
    }

    /// <inheritdoc />
    public XmlReadStatus Pump<TSink>(ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        var carried = _carry is { Length: > 0 };
        return PumpCore(carried ? default : _chunk.Span, ref sink);
    }

    /// <summary>Reads a complete document from characters that are borrowed for this call only.</summary>
    /// <param name="document">The whole document; it must stay unchanged until the call returns and is not retained.</param>
    /// <param name="sink">The sink that receives the events.</param>
    /// <typeparam name="TSink">The sink type.</typeparam>
    /// <returns>The status.</returns>
    internal XmlReadStatus PumpBorrowed<TSink>(ReadOnlySpan<char> document, ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        _isFinal = true;
        return PumpCore(document, ref sink);
    }

    private XmlReadStatus PumpCore<TSink>(ReadOnlySpan<char> chunk, ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (!TryStart(sink.Names, out var early))
        {
            return early;
        }

        var fromCarry = _carry is { Length: > 0 };
        var pos = 0;
        while (true)
        {
            // While a frame is open the tokenizer reads its text, which is final by itself unless it is the text of an
            // external entity that is still being read.
            var inFrame = _frameCount > 0;
            var span = inFrame ? FrameSpan() : (fromCarry ? _carry!.WrittenSpan : chunk).Slice(pos);

            // The fast loop takes what it can of the content first; the token step below then reads one token of what it left.
            if (!inFrame && _phase == Phase.Content && !ReferencePath)
            {
                var taken = RunFast(ref sink, span, out var failed);
                if (failed)
                {
                    return XmlReadStatus.Error;
                }

                pos += taken;
                span = span.Slice(taken);
            }

            if (!Tokenize(span, inFrame ? FrameIsFinal() : _isFinal, out var status, out var token, out var consumed))
            {
                return XmlReadStatus.Error;
            }

            if (inFrame)
            {
                _frames[_frameCount - 1].Offset += consumed;
            }
            else
            {
                pos += consumed;
            }

            if (status == XmlTokenStatus.NeedMoreData)
            {
                if (NeedMore(inFrame, fromCarry, pos, chunk) is { } stop)
                {
                    return stop;
                }

                continue;
            }

            if (status == XmlTokenStatus.End)
            {
                if (!inFrame)
                {
                    return Finish(ref sink) ? XmlReadStatus.Completed : XmlReadStatus.Error;
                }

                if (!PopFrame())
                {
                    return XmlReadStatus.Error;
                }

                continue;
            }

            if (!Handle(ref sink, in token, span))
            {
                return XmlReadStatus.Error;
            }
        }
    }

    // The tokenizer needs more characters: the outer input keeps its tail for the next chunk, a frame refills from its source.
    // Returns the status to hand back to the caller, or null when the pump goes on.
    private XmlReadStatus? NeedMore(bool inFrame, bool fromCarry, int pos, ReadOnlySpan<char> chunk)
    {
        if (inFrame)
        {
            return RefillFrame() ? null : XmlReadStatus.Error;
        }

        KeepTail(fromCarry, pos, chunk);
        return XmlReadStatus.NeedMoreData;
    }

    // False with the status to return when the parser has already failed or finished, or cannot take the name table.
    private bool TryStart(XmlNameTable names, out XmlReadStatus status)
    {
        status = XmlReadStatus.Error;
        if (_diagnostic is not null)
        {
            return false;
        }

        if (_phase == Phase.Done)
        {
            status = XmlReadStatus.Completed;
            return false;
        }

        return _scope is not null || Initialize(names);
    }

    // One tokenizer step with the budgets charged for it; false when a diagnostic was set.
    private bool Tokenize(
        ReadOnlySpan<char> span,
        bool isFinal,
        out XmlTokenStatus status,
        out XmlToken token,
        out int consumed
    )
    {
        // The tokenizer enforces the document and start tag limits on the characters it consumes (frame characters are charged to the
        // expansion budget when the frame opens, not to the document); the text and attribute value budgets are kept here, and the
        // tokenizer cuts a run at what is left of them, so the character that crosses a limit is a token of its own.
        _tokenizer.LimitRun(RunRemaining());
        status = _tokenizer.Next(span, isFinal, out token, out consumed);
        if (status == XmlTokenStatus.Error)
        {
            var failure = _tokenizer.Diagnostic!;
            return Fail(failure.Code, failure.Position);
        }

        return true;
    }

    // The characters that the next run of text or attribute value may still take.
    private long RunRemaining()
    {
        if (_inTag)
        {
            return _attributeCount > 0
                ? _limits.MaxAttributeValueLength - _attributes[_attributeCount - 1].ValueLength
                : long.MaxValue;
        }

        return _phase == Phase.Content ? _text.Limit - _text.Used : long.MaxValue;
    }

    /// <summary>Returns the buffers.</summary>
    public void Dispose()
    {
        CloseSources();
        _carry?.Dispose();
        _spare?.Dispose();
        _scratch?.Dispose();
        _scope?.Release();
        DisposeTag();
    }

    // Keeps the unconsumed tail for the next chunk; a buffer that was fully consumed from the front is compacted only when something was consumed.
    private void KeepTail(bool fromCarry, int consumed, ReadOnlySpan<char> chunk)
    {
        if (fromCarry)
        {
            if (consumed == 0)
            {
                return;
            }

            var spare = _spare ??= new PooledBuffer<char>(256);
            spare.Clear();
            spare.Append(_carry!.WrittenSpan.Slice(consumed));
            (_carry, _spare) = (spare, _carry);
            _spare.Clear();
            return;
        }

        var carry = _carry ??= new PooledBuffer<char>(256);
        carry.Clear();
        carry.Append(chunk.Slice(consumed));
        _chunk = default;
    }

    private bool Initialize(XmlNameTable names)
    {
        try
        {
            _scope = new XmlNamespaceScope(names, _nameEdition);
        }
        catch (InvalidOperationException)
        {
            return Fail(names.IsFrozen ? XmlErrorCodes.XML1116 : XmlErrorCodes.XML1111, Position);
        }

        _names = names;
        return true;
    }

    private bool Finish<TSink>(ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (_phase == Phase.Epilog)
        {
            EndText();
            sink.EndDocument();
            _phase = Phase.Done;
            return true;
        }

        return Fail(_phase == Phase.Content ? XmlErrorCodes.XML0001 : XmlErrorCodes.XML0012, Position);
    }

    private bool Handle<TSink>(ref TSink sink, in XmlToken token, ReadOnlySpan<char> span)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        var position = _frameCount > 0 ? _referencePosition : _tokenizer.TokenPosition;
        EventPosition = position;
        if (_phase == Phase.Start && StartDocument(ref sink, in token, span))
        {
            return true;
        }

        switch (token.Kind)
        {
            case XmlTokenKind.StartTagName:
                return StartTag(token.First(span), position);
            case XmlTokenKind.AttributeName:
                return AttributeName(token.First(span), position);
            case XmlTokenKind.AttributeValueEnd:
                return true;
            case XmlTokenKind.Attribute:
                return AttributeName(token.First(span), position)
                    && (token.Length2 == 0 || AppendValue(token.Second(span), position));
            case XmlTokenKind.StartTag:
                return StartTag(token.First(span), position) && FinishStartTag(ref sink, false);
            case XmlTokenKind.EndTag:
                return EndTagName(token.First(span), position) && EndTagEnd(ref sink);
            case XmlTokenKind.StartTagEnd:
                return FinishStartTag(ref sink, false);
            case XmlTokenKind.EmptyTagEnd:
                return FinishStartTag(ref sink, true);
            case XmlTokenKind.EndTagName:
                return EndTagName(token.First(span), position);
            case XmlTokenKind.EndTagEnd:
                return EndTagEnd(ref sink);
            case XmlTokenKind.Text:
                return _inTag
                    ? AppendValue(token.First(span), position)
                    : EmitText(ref sink, token.First(span), XmlTextKind.Text, true, position);
            case XmlTokenKind.LineBreak:
                return EmitText(ref sink, InlineSpan(in token), XmlTextKind.LineBreak, true, position);
            case XmlTokenKind.Reference:
                return _inTag
                    ? AppendValue(InlineSpan(in token), position)
                    : EmitText(ref sink, InlineSpan(in token), XmlTextKind.Reference, false, position);
            case XmlTokenKind.EntityReference:
                if (!EnterEntity(token.First(span), position))
                {
                    return false;
                }

                if (!_inTag)
                {
                    ReportSkipped(ref sink);
                }

                return true;
            case XmlTokenKind.CDataStart:
                return _phase == Phase.Content || Fail(XmlErrorCodes.XML0018, position);
            case XmlTokenKind.CData:
                return EmitText(
                    ref sink,
                    token.InlineCount > 0 ? InlineSpan(in token) : token.First(span),
                    XmlTextKind.CData,
                    false,
                    position
                );
            case XmlTokenKind.Comment:
                return EmitComment(ref sink, token.First(span), position);
            case XmlTokenKind.ProcessingInstruction:
                return EmitProcessingInstruction(ref sink, token.First(span), token.Second(span), position);
            default:
                return EmitDoctype(ref sink, span, position);
        }
    }

    // Starts the document with the first token; returns true when the token was the XML declaration and is fully handled.
    private bool StartDocument<TSink>(ref TSink sink, in XmlToken token, ReadOnlySpan<char> span)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        _phase = Phase.Prolog;
        if (token.Kind != XmlTokenKind.Declaration)
        {
            sink.StartDocument(default);
            return false;
        }

        _standalone = token.Char0 == 'y';
        var declaration = new XmlDeclaration(
            token.First(span),
            token.Second(span),
            token.Char0 == '\0' ? null : token.Char0 == 'y'
        );
        sink.StartDocument(in declaration);
        return true;
    }

    private ReadOnlySpan<char> InlineSpan(scoped in XmlToken token)
    {
        _inline[0] = token.Char0;
        _inline[1] = token.Char1;
        return new ReadOnlySpan<char>(_inline, 0, token.InlineCount);
    }

    private bool EmitText<TSink>(
        ref TSink sink,
        ReadOnlySpan<char> text,
        XmlTextKind kind,
        bool blankAllowedOutside,
        XmlPosition position
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (_phase != Phase.Content)
        {
            // White space outside the root element is valid but not part of the document. The error is at the first character
            // that is not white space (a text run holds no line break), so it does not depend on where a chunk edge splits the run.
            var at = blankAllowedOutside ? FirstNonBlank(text) : 0;
            return at < 0
                || Fail(
                    XmlErrorCodes.XML0018,
                    new XmlPosition(position.Line, position.Column + at, position.CharOffset + at)
                );
        }

        if (!_textOpen)
        {
            if (!_nodes.TryCharge(1))
            {
                return Fail(XmlErrorCodes.XML1108, position);
            }

            _textOpen = true;
        }

        if (!_text.TryCharge(text.Length))
        {
            return Fail(XmlErrorCodes.XML1107, position);
        }

        sink.Text(text, kind);
        return true;
    }

    private bool EmitComment<TSink>(ref TSink sink, ReadOnlySpan<char> text, XmlPosition position)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        EndText();
        if (!_nodes.TryCharge(1))
        {
            return Fail(XmlErrorCodes.XML1108, position);
        }

        sink.Comment(_frameCount > 0 ? text : NormalizeLineEnds(text));
        return true;
    }

    private bool EmitProcessingInstruction<TSink>(
        ref TSink sink,
        ReadOnlySpan<char> target,
        ReadOnlySpan<char> data,
        XmlPosition position
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        EndText();
        if (!_nodes.TryCharge(1))
        {
            return Fail(XmlErrorCodes.XML1108, position);
        }

        // Namespaces in XML 1.0, production [17]: a processing instruction target is an NCName.
        if (target.IndexOf(':') >= 0)
        {
            return Fail(XmlErrorCodes.XML3004, position);
        }

        var status = _names!.TryIntern(target, out var symbol);
        if (status != XmlNameTableStatus.Ok)
        {
            return Fail(NameTableError(status), position);
        }

        sink.ProcessingInstruction(symbol, _frameCount > 0 ? data : NormalizeLineEnds(data));
        return true;
    }

    private bool EmitDoctype<TSink>(ref TSink sink, ReadOnlySpan<char> span, XmlPosition position)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (_phase != Phase.Prolog || _doctypeSeen)
        {
            return Fail(XmlErrorCodes.XML0011, position);
        }

        var parts = _tokenizer.LastDoctype;
        var info = new XmlDoctypeInfo(
            XmlDoctypeParts.Slice(span, parts.Name),
            XmlDoctypeParts.Slice(span, parts.PublicId),
            XmlDoctypeParts.Slice(span, parts.SystemId),
            XmlDoctypeParts.Slice(span, parts.Subset)
        );
        if (_doctypeHandler is IXmlDoctypeOrigin { RecordsLocations: true } origin)
        {
            origin.SubsetStart = Advance(position, span.Slice(0, parts.Subset.Start));
        }

        _documentXml11 = _tokenizer.IsXml11;
        if (_doctypeHandler is DtdDoctypeHandler dtdHandler)
        {
            dtdHandler.Standalone = _standalone;
            dtdHandler.Xml11 = _documentXml11;
        }

        var error = _doctypeHandler!.Handle(in info);
        if (error is not null)
        {
            return Fail(error, position);
        }

        _doctypeSeen = true;
        sink.Doctype(in info);
        if (_doctypeHandler is DtdDoctypeHandler { Declarations: { } declarations })
        {
            // Only a sink of a reference type is offered the event: a boxed copy of a struct sink would lose its state.
#if NET9_0_OR_GREATER
            var target = !typeof(TSink).IsValueType
                ? Unsafe.As<TSink, object>(ref sink) as IXmlDoctypeDeclarationsSink
                : null;
#else
            var target = !typeof(TSink).IsValueType ? sink as IXmlDoctypeDeclarationsSink : null;
#endif
            target?.DoctypeDeclarations(declarations);
        }

        return true;
    }

    // The position after `text`, which starts at `start`; a line end is LF, CR LF, or a lone CR.
    private static XmlPosition Advance(XmlPosition start, ReadOnlySpan<char> text)
    {
        var line = start.Line;
        var column = start.Column;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n' || (c == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n')))
            {
                line++;
                column = 1;
            }
            else if (c != '\r')
            {
                column++;
            }
        }

        return new XmlPosition(line, column, start.CharOffset + text.Length);
    }

    // Any event other than text ends the current text node and its length budget.
    private void EndText()
    {
        _text.Reset();
        _textOpen = false;
    }

    // Line ends are normalized to LF (section 2.11) in atomic tokens of the document; text and attribute values arrive normalized,
    // and the replacement text of an entity was normalized when the entity was declared, so it is not touched again.
    private static readonly char[] Xml11LineEnds = ['\r', '\u0085', '\u2028'];

    private ReadOnlySpan<char> NormalizeLineEnds(ReadOnlySpan<char> text)
    {
        // Version 1.1 (section 2.11): NEL and LINE SEPARATOR are line ends, and CR NEL is one pair like CR LF.
        var xml11 = _tokenizer.IsXml11;
        if (xml11 ? text.IndexOfAny(Xml11LineEnds) < 0 : text.IndexOf('\r') < 0)
        {
            return text;
        }

        var scratch = _scratch ??= new PooledBuffer<char>(256);
        scratch.Clear();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' || (xml11 && text[i] is '\u0085' or '\u2028'))
            {
                scratch.Append('\n');
                if (
                    text[i] == '\r'
                    && i + 1 < text.Length
                    && (text[i + 1] == '\n' || (xml11 && text[i + 1] == '\u0085'))
                )
                {
                    i++;
                }
            }
            else
            {
                scratch.Append(text[i]);
            }
        }

        return scratch.WrittenSpan;
    }

    // The index of the first character that is not white space, -1 when the text is blank.
    private static int FirstNonBlank(ReadOnlySpan<char> text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is not (' ' or '\t' or '\r' or '\n'))
            {
                return i;
            }
        }

        return -1;
    }

    private static XmlErrorCode NameTableError(XmlNameTableStatus status) =>
        status == XmlNameTableStatus.Frozen ? XmlErrorCodes.XML1116 : XmlErrorCodes.XML1111;

    // An error inside a frame carries the position of the outer reference, never a position inside the replacement text.
    private bool Fail(XmlErrorCode code, XmlPosition position)
    {
        _diagnostic =
            _frameCount > 0 && _entityStack is { Depth: > 0 } stack
                ? new XmlDiagnostic(code, _referencePosition, stack.Depth, stack.InnermostName)
                : new XmlDiagnostic(code, _frameCount > 0 ? _referencePosition : position);
        CloseSources();
        return false;
    }
}
