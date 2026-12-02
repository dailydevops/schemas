namespace NetEvolve.Schemas.Xml.Dtd.Declarations;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Document;
using NetEvolve.Schemas.Xml.Text.CharClasses;

// The part of the declaration parser that reads external text (XML-20, #291). It lives with the external subset code and
// extends DtdSubsetParser: the external subset and the external parameter entities, parameter-entity references inside
// declarations (section 4.4.8), parameter-entity references inside entity values (section 4.4.5), and conditional sections
// (section 3.4).
internal sealed partial class DtdSubsetParser
{
    // The frames of the parameter entities that are included inside a declaration; each one holds the text to return to and
    // the entity that was read for the included text, which closes when the frame returns.
    private readonly List<(
        string Text,
        int Position,
        bool InExternal,
        string? BaseUri,
        ExternalSubsetText? ChildOwner,
        DtdTextCursor Cursor,
        ExternalSubsetText? Source,
        long Discarded,
        long UnitFrom
    )> _frames = [];

    // The parameter entities whose replacement text is open, outermost first (WFC No Recursion).
    private readonly List<DtdEntityDeclaration> _open = [];
    private string? _baseUri;
    private int _depth;
    private int _frameBase;
    private int _sectionDepth;
    private bool _inExternal;

    // The rest of the external entity whose text is `_text`, the sequence or the frame that is current: `_text` is a window
    // that is refilled from it when a scanner reaches its end (#699). Null when the text is complete.
    private ExternalSubsetText? _source;

    // The characters that refills dropped from the front of the window, and where the unit of the sequence that is parsed
    // starts in the same count; negative when no unit is bounded (inside a frame, an IGNORE section, between units).
    private long _discarded;
    private long _unitFrom = -1;

    // The number of texts that are open around the current position: the sequences and the frames of this sequence.
    private int Nesting => _depth + _frames.Count - _frameBase;

    private (
        string Text,
        int Position,
        int Depth,
        bool InExternal,
        string? BaseUri,
        int FrameBase,
        int SectionDepth,
        ExternalSubsetText? Source,
        DtdTextCursor Cursor,
        long Discarded,
        long UnitFrom
    ) SaveContext() =>
        (
            _text,
            _pos,
            _depth,
            _inExternal,
            _baseUri,
            _frameBase,
            _sectionDepth,
            _source,
            _cursor,
            _discarded,
            _unitFrom
        );

    private void RestoreContext(
        (
            string Text,
            int Position,
            int Depth,
            bool InExternal,
            string? BaseUri,
            int FrameBase,
            int SectionDepth,
            ExternalSubsetText? Source,
            DtdTextCursor Cursor,
            long Discarded,
            long UnitFrom
        ) saved
    ) =>
        (
            _text,
            _pos,
            _depth,
            _inExternal,
            _baseUri,
            _frameBase,
            _sectionDepth,
            _source,
            _cursor,
            _discarded,
            _unitFrom
        ) = saved;

    private bool IsOpen(DtdEntityDeclaration entity)
    {
        for (var i = 0; i < _open.Count; i++)
        {
            if (ReferenceEquals(_open[i], entity))
            {
                return true;
            }
        }

        return false;
    }

    // Counts one element, attribute, entity, or notation declaration against the limit of the document (design #122, section 9).
    private bool CountDeclaration() => ++_declarations <= _maxDeclarations || Fail(DtdLimitCodes.XML1119);

    // Charges the characters of an internal replacement text to the one budget of the document.
    private bool Charge(int count)
    {
        if (_external is not null)
        {
            return _external.TryChargeExpansion(count);
        }

        _expanded += count;
        return _expanded <= _limits.MaxEntityExpansionCharacters;
    }

    private bool TryOpen(DtdEntityDeclaration entity, out ExternalSubsetText? opened) =>
        _external!.TryOpen(
            ResourceKind.ExternalParameterEntity,
            entity.Name,
            entity.PublicId,
            entity.SystemId!,
            entity.BaseUri,
            out opened,
            out var error
        ) || Fail(error!);

    // Productions 30 and 31: the external subset follows the internal one, so its declarations bind later.
    private bool ParseExternalSubset(string name, string? publicId, string systemId, string? baseUri)
    {
        ExternalSubsetText? opened = null;
        try
        {
            if (
                !_external!.TryOpen(
                    ResourceKind.ExternalSubset,
                    name,
                    publicId,
                    systemId,
                    baseUri,
                    out opened,
                    out var error
                )
            )
            {
                return Fail(error!);
            }

            return ParseSequence(
                string.Empty,
                0,
                inExternal: true,
                opened!.BaseUri,
                opened,
                new DtdTextCursor(opened.BaseUri, 1, 1)
            );
        }
        finally
        {
            opened?.Dispose();
        }
    }

    // Leaves the frames that an error left open; their entities close.
    private void CloseFrames()
    {
        for (var i = _frames.Count - 1; i >= _frameBase; i--)
        {
            _frames[i].ChildOwner?.Dispose();
            _open.RemoveAt(_open.Count - 1);
        }

        _frames.RemoveRange(_frameBase, _frames.Count - _frameBase);
    }

    // Returns to the text that included the current one; false when this sequence has no open frame.
    private bool PopFrame()
    {
        if (_frames.Count <= _frameBase)
        {
            return false;
        }

        var frame = _frames[_frames.Count - 1];
        _frames.RemoveAt(_frames.Count - 1);
        _open.RemoveAt(_open.Count - 1);
        (_text, _pos, _inExternal, _baseUri, _cursor, _source, _discarded, _unitFrom) = (
            frame.Text,
            frame.Position,
            frame.InExternal,
            frame.BaseUri,
            frame.Cursor,
            frame.Source,
            frame.Discarded,
            frame.UnitFrom
        );
        frame.ChildOwner?.Dispose();

        return true;
    }

    // White space inside a declaration of external text: references are included, the end of a frame returns to its parent.
    private bool SkipIncludedSpaces(bool any)
    {
        while (_error is null)
        {
            if (_pos >= _text.Length)
            {
                if (!PopFrame())
                {
                    break;
                }
            }
            else if (_text[_pos] == '%' && StartsReference())
            {
                if (!TryEnterReference())
                {
                    break;
                }
            }
            else
            {
                break;
            }

            any = true;
            _ = SkipPlainSpaces();
        }

        return any;
    }

    // A percent sign that is followed by a name start character begins a reference; any other one is for the caller.
    private bool StartsReference()
    {
        // The percent sign, and a name start character that may be a surrogate pair.
        _ = Have(3);

        return _pos + 1 < _text.Length && XmlNameClass.NameLength(_nameEdition, _text.AsSpan(_pos + 1)) > 0;
    }

    // Production 69 inside a declaration; the reference is at the position. The replacement text becomes the current text
    // until its end; an undeclared entity is skipped (VC Entity Declared), an external one is read through the loader.
    private bool TryEnterReference()
    {
        var at = Here();
        _pos++;
        if (!ScanName(out var name))
        {
            return false;
        }

        if (!Current(';'))
        {
            return FailHere();
        }

        _pos++;
        _builder.HasParameterEntityReferences = true;
        if (!_builder.TryGetParameterEntity(name, out var entity))
        {
            _builder.AddUndeclaredParameterEntityReference(name, at);

            return true;
        }

        if (IsOpen(entity))
        {
            return Fail(XmlErrorCodes.XML0020);
        }

        if (Nesting + 1 > _limits.MaxEntityDepth)
        {
            return Fail(XmlErrorCodes.XML1110);
        }

        return PushFrame(entity, at);
    }

    // The entity closes when the frame returns to its parent; an error closes it with the sequence.
    private bool PushFrame(DtdEntityDeclaration entity, DocumentLocation at)
    {
        ExternalSubsetText? owner = null;
        try
        {
            var text = entity.Value;
            var baseUri = _baseUri;
            var cursor = new DtdTextCursor(at.Source, at.Line, at.Column, pinned: true);
            if (text is null)
            {
                if (!TryOpen(entity, out owner))
                {
                    return false;
                }

                // The entity is read through a window of its own while it is scanned; its characters are charged to the
                // expansion budget by the frame, so no other bound applies (#699).
                text = string.Empty;
                baseUri = owner!.BaseUri;
                cursor = new DtdTextCursor(baseUri, 1, 1);
            }
            else if (!Charge(text.Length))
            {
                return Fail(XmlErrorCodes.XML1109);
            }

            _frames.Add((_text, _pos, _inExternal, _baseUri, owner, _cursor, _source, _discarded, _unitFrom));
            _open.Add(entity);
            (_text, _pos, _baseUri, _cursor, _source, _discarded, _unitFrom) = (
                text!,
                0,
                baseUri,
                cursor,
                owner,
                0,
                -1
            );
            owner = null;

            return true;
        }
        finally
        {
            owner?.Dispose();
        }
    }

    // Production 69 inside an entity value of external text (section 4.4.5): the replacement text is included in the
    // literal as if it were part of it. An undeclared entity includes nothing (VC Entity Declared).
    private bool IncludeParameterEntity(StringBuilder builder, string source, int percent, int level, out int next)
    {
        next = percent + 1;
        var length = XmlNameClass.NameLength(_nameEdition, source.AsSpan(next));
        if (length == 0 || next + length >= source.Length || source[next + length] != ';')
        {
            return Fail(XmlErrorCodes.XML0011);
        }

        var name = source.Substring(next, length);
        next += length + 1;
        _builder.HasParameterEntityReferences = true;
        if (!_builder.TryGetParameterEntity(name, out var entity))
        {
            _builder.AddUndeclaredParameterEntityReference(name, Here());

            return true;
        }

        if (IsOpen(entity))
        {
            return Fail(XmlErrorCodes.XML0020);
        }

        var inner = level + 1;
        if (Nesting + inner > _limits.MaxEntityDepth)
        {
            return Fail(XmlErrorCodes.XML1110);
        }

        _open.Add(entity);
        var ok = IncludeEntityText(builder, entity, inner);
        _open.RemoveAt(_open.Count - 1);

        return ok;
    }

    private bool IncludeEntityText(StringBuilder builder, DtdEntityDeclaration entity, int inner)
    {
        if (entity.Value is not null)
        {
            return Charge(entity.Value.Length)
                ? AppendEntityValue(builder, entity.Value, inner)
                : Fail(XmlErrorCodes.XML1109);
        }

        ExternalSubsetText? opened = null;
        try
        {
            if (!TryOpen(entity, out opened))
            {
                return false;
            }

            return AppendStreamed(builder, opened!, inner);
        }
        finally
        {
            opened?.Dispose();
        }
    }

    // Productions 61 to 65; `<![` is consumed. The keyword may come from a parameter entity.
    private bool ParseConditionalSection()
    {
        _ = SkipSpaces();
        var include = Match("INCLUDE");
        if (!include && !Match("IGNORE"))
        {
            return Fail(XmlErrorCodes.XML0011);
        }

        _ = SkipSpaces();
        if (!Current('['))
        {
            return FailHere();
        }

        // Proper Conditional Section/PE Nesting (section 3.4): the `[` comes from another text than the `<![`.
        var reported = _record && !ReferenceEquals(_unitCursor, _cursor);
        if (reported)
        {
            _builder.AddAnomaly(DtdAnomalyKind.ConditionalSectionNesting, _unitLocation);
        }

        _pos++;
        if (!include)
        {
            return SkipIgnoredContents();
        }

        if (_sectionDepth >= _limits.MaxElementDepth)
        {
            return Fail(XmlErrorCodes.XML1102);
        }

        _sectionDepth++;
        if (_record)
        {
            _sections.Add((_unitCursor, _unitLocation, reported));
        }

        return true;
    }

    // `]]>` of an INCLUDE section is consumed.
    private bool CloseSection()
    {
        _sectionDepth--;
        if (_record)
        {
            var (cursor, location, reported) = _sections[_sections.Count - 1];
            _sections.RemoveAt(_sections.Count - 1);
            if (!reported && !ReferenceEquals(cursor, _cursor))
            {
                _builder.AddAnomaly(DtdAnomalyKind.ConditionalSectionNesting, location);
            }
        }

        return true;
    }

    // Productions 64 and 65: the contents of an IGNORE section are not parsed; nested `<![` and `]]>` pairs balance. In a
    // streamed entity the section is skipped window by window: only the nesting level and the last two characters, which may
    // begin a marker, are carried across a refill.
    private bool SkipIgnoredContents()
    {
        var level = 1;
        _unitFrom = -1;
        var open = _text.IndexOf("<![", _pos, StringComparison.Ordinal);
        var close = -1;
        while (level > 0)
        {
            // The closer is searched again only when the scan has passed it (or none was found in the window), so the
            // openers that nest before it do not each scan to the same closer.
            if (close < _pos)
            {
                close = _text.IndexOf("]]>", _pos, StringComparison.Ordinal);
            }

            if (close < 0)
            {
                // The openers that are left in the window nest deeper; the closers are still to come.
                while (open >= 0)
                {
                    level++;
                    _pos = open + 3;
                    open = _text.IndexOf("<![", _pos, StringComparison.Ordinal);
                }

                if (_source is not { IsEnd: false })
                {
                    return Fail(XmlErrorCodes.XML0011);
                }

                _pos = Math.Max(_pos, _text.Length - 2);
                if (!Refill())
                {
                    return false;
                }

                open = _text.IndexOf("<![", _pos, StringComparison.Ordinal);
                continue;
            }

            if (open >= 0 && open < close)
            {
                level++;
                _pos = open + 3;
            }
            else
            {
                level--;
                _pos = close + 3;
            }

            if (open >= 0 && open < _pos)
            {
                open = _text.IndexOf("<![", _pos, StringComparison.Ordinal);
            }
        }

        return true;
    }

    // Appends the replacement text of an external entity to an entity value chunk by chunk (section 4.4.5): the entity is not
    // buffered completely. A reference that the end of a chunk cuts stays behind until more text arrives; while it is held,
    // the text is looked at again only when it has doubled, so the work stays linear.
    private bool AppendStreamed(StringBuilder builder, ExternalSubsetText entity, int level)
    {
        var pending = new StringBuilder();
        var held = 0;
        bool more;
        do
        {
            more = entity.TryAppend(pending);
            if (more && pending.Length < 2 * held)
            {
                continue;
            }

            var window = pending.ToString();
            var end = more ? CompleteLength(window) : window.Length;
            if (!AppendEntityValue(builder, end == window.Length ? window : window.Substring(0, end), level))
            {
                return false;
            }

            held = window.Length - end;
            _ = pending.Clear().Append(window, end, held);
        } while (more);

        return entity.Error is null || Fail(entity.Error);
    }

    // The length of the part of `window` that ends before a reference whose semicolon has not arrived yet.
    private static int CompleteLength(string window)
    {
        for (var start = window.Length - 1; start >= 0; start--)
        {
            if (window[start] is '&' or '%')
            {
                return window.AsSpan(start).IndexOf(';') < 0 ? start : window.Length;
            }
        }

        return window.Length;
    }

    // Makes `count` characters available from the position by refilling the window, unless the text ends first or an error
    // is reported; false when fewer are available. The position and every index of the window change by a refill, so a
    // caller keeps offsets from the position, never indices.
    private bool Have(int count)
    {
        while (_text.Length - _pos < count && _source is { IsEnd: false } && _error is null)
        {
            if (!Refill())
            {
                return false;
            }
        }

        return _text.Length - _pos >= count;
    }

    // The offset from the position of `marker` at or after the offset `from`, refilling the window until it shows up; -1 when
    // the text ends first. A marker may be cut by the end of the window, so the search resumes before it.
    private int Find(string marker, int from)
    {
        while (true)
        {
            var at = _text.IndexOf(marker, _pos + from, StringComparison.Ordinal);
            if (at >= 0)
            {
                return at - _pos;
            }

            if (_source is not { IsEnd: false } || _error is not null)
            {
                return -1;
            }

            from = Math.Max(from, _text.Length - _pos - marker.Length + 1);
            if (!Refill())
            {
                return -1;
            }
        }
    }

    // Replaces the window with its unread rest and the next chunks of the source, at least doubling the rest so that the
    // work stays linear in the length of the token. A unit of the sequence is bounded by MaxDoctypeLength (XML1115, design
    // #108 AP12): the window reaches its end inside the unit, so a unit that has that length is an error. An entity that is
    // included inside a declaration has no such bound: the frame charges its characters to the expansion budget (#699).
    private bool Refill()
    {
        if (_unitFrom >= 0 && _discarded + _text.Length - _unitFrom >= _limits.MaxDoctypeLength)
        {
            return Fail(XmlErrorCodes.XML1115);
        }

        var rest = _text.Length - _pos;
        _ = Here();
        var builder = new StringBuilder(_text, _pos, rest, rest + RefillCapacity);
        do
        {
            if (!_source!.TryAppend(builder))
            {
                break;
            }
        } while (builder.Length < 2 * rest);

        _discarded += _pos;
        _text = builder.ToString();
        _pos = 0;
        _cursor.Restart();

        return _source.Error is null || Fail(_source.Error);
    }

    private const int RefillCapacity = 4096;
}
