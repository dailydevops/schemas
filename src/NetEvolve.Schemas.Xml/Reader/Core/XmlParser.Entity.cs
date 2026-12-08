namespace NetEvolve.Schemas.Xml.Reader.Core;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.References;
using NetEvolve.Schemas.Xml.Text.CharClasses;

internal sealed partial class XmlParser
{
    // One open expansion. A content frame keeps the tokenizer state of the input it interrupts and the open element depth
    // it must return to; an attribute value frame only walks its text. The frame of an external entity has no text: its
    // pending characters are the unconsumed tail of the chunks read from the source, refilled when the tokenizer asks.
    [StructLayout(LayoutKind.Auto)]
    private struct EntityFrame
    {
        internal XmlTokenizer Saved;
        internal string? Text;
        internal int Offset;
        internal int ElementDepth;
        internal IXmlEntityText? Source;
        internal PooledBuffer<char>? Pending;
        internal bool SourceEnded;
    }

#if NET
    private static readonly System.Buffers.SearchValues<char> AttributeStops = System.Buffers.SearchValues.Create(
        "&<\t\r\n"
    );
#else
    private static readonly char[] AttributeStops = ['&', '<', '\t', '\r', '\n'];
#endif

    // Built once: the guard of the factory allocates on netstandard2.0, so it must not run for every frame.
    private readonly XmlTokenizer _replacementTokenizer;
    private EntityFrame[] _frames = [];
    private int _frameCount;
    private XmlPosition _referencePosition;
    private bool _standalone;
    private bool _documentXml11;

    // The open element depth the innermost content frame started at; zero outside of a frame.
    private int FrameElementDepth => _frameCount > 0 ? _frames[_frameCount - 1].ElementDepth : 0;

    // The base URI of the entity whose text is being read; without an entity input stack there is none.
    internal string? EntityBaseUri => _entityStack?.BaseUri;

    private ReadOnlySpan<char> FrameSpan()
    {
        ref var frame = ref _frames[_frameCount - 1];
        return frame.Pending is { } pending ? pending.WrittenSpan.Slice(frame.Offset) : frame.Text.AsSpan(frame.Offset);
    }

    // The text of an internal frame is final by itself; the text of an external frame is final once its source has ended.
    private bool FrameIsFinal()
    {
        ref var frame = ref _frames[_frameCount - 1];
        return frame.Pending is null || frame.SourceEnded;
    }

    // A reference to an entity that is not predefined (sections 4.1 and 4.4): outside the root element it is text, so it is
    // not allowed there; inside, the stack decides and the expansion is read as a frame.
    private bool EnterEntity(ReadOnlySpan<char> name, XmlPosition position)
    {
        if (!_inTag && _phase != Phase.Content)
        {
            return Fail(XmlErrorCodes.XML0018, position);
        }

        IXmlEntityText? external = null;
        try
        {
            var error = _entityStack!.Enter(name, _inTag, _standalone, out var replacement, out external);
            if (error is not null)
            {
                return Fail(error, position);
            }

            if (replacement is null && external is null)
            {
                RecordSkipped(name, position);
                return true;
            }

            if (_frameCount == 0)
            {
                _referencePosition = position;
            }

            if (external is not null)
            {
                // The frame owns the text from here on.
                var owned = external;
                external = null;
                return PushExternalFrame(owned);
            }

            return _inTag ? ExpandInAttributeValue(replacement!, position) : PushContentFrame(replacement!);
        }
        finally
        {
            external?.Dispose();
        }
    }

    // The replacement text of an internal entity belongs to the document entity, so it is scanned with the version of the document.
    private bool PushContentFrame(string text)
    {
        PushFrame(text);
        return EnterContentFrame(_documentXml11);
    }

    // The text of an external entity is read through the source as the tokenizer asks for more.
    private bool PushExternalFrame(IXmlEntityText source)
    {
        PushFrame(string.Empty);
        ref var frame = ref _frames[_frameCount - 1];
        frame.Source = source;
        frame.Pending = new PooledBuffer<char>();

        // Section 4.3.4: an external entity is scanned with the rules of its own version.
        return EnterContentFrame(source.IsXml11);
    }

    private bool EnterContentFrame(bool xml11)
    {
        _frames[_frameCount - 1].Saved = _tokenizer;
        _frames[_frameCount - 1].ElementDepth = _depth;
        _tokenizer = _replacementTokenizer;
        _tokenizer.SetEntityVersion(xml11);

        return true;
    }

    private void PushFrame(string text)
    {
        if (_frameCount == _frames.Length)
        {
            Array.Resize(ref _frames, Math.Max(4, _frameCount * 2));
        }

        ref var frame = ref _frames[_frameCount++];
        frame.Text = text;
        frame.Offset = 0;
        frame.Source = null;
        frame.Pending = null;
        frame.SourceEnded = false;
    }

    // Reads more of the text of the innermost external frame; false when the diagnostic is set. A frame whose text is
    // complete cannot be refilled: the tokenizer then stopped inside a construct, which the replacement text must not do.
    private bool RefillFrame()
    {
        ref var frame = ref _frames[_frameCount - 1];
        if (frame.Pending is not { } pending || frame.SourceEnded)
        {
            return Fail(XmlErrorCodes.XML0001, _referencePosition);
        }

        // Only the characters of the construct that is still open stay in the buffer.
        if (frame.Offset > 0)
        {
            var spare = _spare ??= new PooledBuffer<char>(256);
            spare.Clear();
            spare.Append(pending.WrittenSpan.Slice(frame.Offset));
            pending.Clear();
            pending.Append(spare.WrittenSpan);
            spare.Clear();
            frame.Offset = 0;
        }

        if (frame.Source!.TryRead(out var chunk))
        {
            pending.Append(chunk.Span);
            return true;
        }

        frame.SourceEnded = true;
        return frame.Source.Error is not { } error || Fail(error, _referencePosition);
    }

    // Closes the text of every open external frame; the frames themselves stay, because the position of a diagnostic needs them.
    private void CloseSources()
    {
        for (var i = 0; i < _frameCount; i++)
        {
            ref var frame = ref _frames[i];
            frame.Source?.Dispose();
            frame.Source = null;
            frame.Pending?.Dispose();
            frame.Pending = null;
        }
    }

    // The replacement text must have closed every element it opened (section 4.3.2: it matches the production content).
    private bool PopFrame()
    {
        ref var frame = ref _frames[_frameCount - 1];
        if (_depth != frame.ElementDepth)
        {
            return Fail(XmlErrorCodes.XML0001, _referencePosition);
        }

        _tokenizer = frame.Saved;
        frame.Text = null;
        frame.Source?.Dispose();
        frame.Source = null;
        frame.Pending?.Dispose();
        frame.Pending = null;
        _frameCount--;
        _entityStack!.Leave();

        return true;
    }

    // Section 3.3.3 for the replacement text of an entity in an attribute value, and for the literal of a default value
    // (isLiteral, XML-16): references expand recursively, a literal
    // '<' is rejected (WFC No < in Attribute Values), TAB, CR, and LF become one space each (CR LF written as
    // two character references is two spaces, #645), character references stay unnormalized, and quotes are ordinary
    // characters. The frames live on the same stack as the content frames and are all closed again
    // when the walk returns.
    private bool ExpandInAttributeValue(string replacement, XmlPosition position, bool isLiteral = false)
    {
        var floor = _frameCount;
        PushFrame(replacement);
        while (_frameCount > floor)
        {
            ref var frame = ref _frames[_frameCount - 1];
            var text = frame.Text.AsSpan();
            if (frame.Offset >= text.Length)
            {
                frame.Text = null;
                _frameCount--;

                // The literal of a default is no entity: its frame was never entered, so it is not left.
                if (!isLiteral || _frameCount > floor)
                {
                    _entityStack!.Leave();
                }

                continue;
            }

            var rest = text.Slice(frame.Offset);
            var run = rest.IndexOfAny(AttributeStops);
            if (run != 0)
            {
                var length = run < 0 ? rest.Length : run;
                frame.Offset += length;
                if (
                    (
                        _tokenizer.IsXml11
                            ? XmlCharClass.IndexOfNonChar11(rest.Slice(0, length))
                            : XmlCharClass.IndexOfNonChar(rest.Slice(0, length))
                    ) >= 0
                )
                {
                    return Fail(XmlErrorCodes.XML0002, position);
                }

                if (!AppendValue(rest.Slice(0, length), position))
                {
                    return false;
                }

                continue;
            }

            if (!ExpandAttributeMarkup(ref frame, rest, position))
            {
                return false;
            }
        }

        return true;
    }

    // Handles the character at the front of `rest`, one of '&', '<', TAB, CR, or LF.
    private bool ExpandAttributeMarkup(ref EntityFrame frame, ReadOnlySpan<char> rest, XmlPosition position)
    {
        switch (rest[0])
        {
            case '<':
                return Fail(XmlErrorCodes.XML0013, position);
            case '&':
                break;
            default:
                // The line ends of the entity value were normalized when it was declared: every CR or LF here is a white
                // space character of its own, so CR LF written as two character references gives two spaces.
                frame.Offset++;
                var space = XmlToken.Inline(XmlTokenKind.Reference, ' ');
                return AppendValue(InlineSpan(in space), position);
        }

        var error = XmlReferenceResolver.TryParseReference(
            rest,
            out var length,
            out var codePoint,
            _nameEdition,
            _tokenizer.IsXml11
        );
        if (error is null)
        {
            frame.Offset += length;
            var character = XmlToken.InlineCodePoint(XmlTokenKind.Reference, codePoint);
            return AppendValue(InlineSpan(in character), position);
        }

        if (!ReferenceEquals(error, XmlErrorCodes.XML0008))
        {
            return Fail(error, position);
        }

        // The frame reference is not used after the push, which may move the array.
        frame.Offset += length;
        var failure = _entityStack!.Enter(rest.Slice(1, length - 2), true, _standalone, out var inner, out _);
        if (failure is not null)
        {
            return Fail(failure, position);
        }

        if (inner is not null)
        {
            PushFrame(inner);
        }
        else
        {
            RecordSkipped(rest.Slice(1, length - 2), position);
        }

        return true;
    }

    // A skipped reference (an undeclared entity that is not a well-formedness error, section 4.1) waits here until the
    // parser reaches a point where it can tell the sink: right after the reference in content, after the start element
    // for a reference in an attribute value.
    private void RecordSkipped(ReadOnlySpan<char> name, XmlPosition position) =>
        (_skipped ??= []).Add((name.ToString(), position));

    private void ReportSkipped<TSink>(ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (_skipped is not { Count: > 0 } skipped)
        {
            return;
        }

        // Only a sink of a reference type is offered the event: a boxed copy of a struct sink would lose its state.
#if NET9_0_OR_GREATER
        var target = !typeof(TSink).IsValueType ? Unsafe.As<TSink, object>(ref sink) as IXmlSkippedEntitySink : null;
#else
        var target = !typeof(TSink).IsValueType ? sink as IXmlSkippedEntitySink : null;
#endif
        if (target is not null)
        {
            foreach (var (name, position) in skipped)
            {
                EventPosition = position;
                target.SkippedEntityReference(name.AsSpan(), position);
            }
        }

        skipped.Clear();
    }
}
