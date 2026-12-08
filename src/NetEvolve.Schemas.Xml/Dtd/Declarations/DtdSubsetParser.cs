namespace NetEvolve.Schemas.Xml.Dtd.Declarations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Document;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Parses the declarations of the internal subset (productions 28 and 29, 45 to 60, 70 to 76, 82 and 83) into a
/// <see cref="DtdDeclarations"/> model, and, when an <see cref="ExternalSubsetReader"/> is given, of the external subset and
/// the external parameter entities (productions 30 and 31, 61 to 65). The subset is one complete token, so the parser is
/// not resumable; chunking is already resolved by the tokenizer.
/// </summary>
/// <remarks>
/// Limitations: the external subset and the external parameter entities are read only when a reader is given (the options of
/// external access), otherwise they are skipped; a parameter-entity reference between declarations includes the replacement
/// text, which must hold complete declarations (WFC PE Between Declarations); a reference inside a declaration is
/// recognized in external text only (WFC PEs in Internal Subset), and in an entity value there it is included in the
/// literal; the nesting validity constraints of parameter entities and conditional sections (Proper Declaration/PE Nesting,
/// Proper Group/PE Nesting, Proper Conditional Section/PE Nesting) and a dropped second element declaration are recorded as
/// anomaly facts, and the location of each declaration as well, only when the caller asks for them (design #122, D4; #608),
/// and the document step reports them (XML-67); the location of an internal parameter entity's replacement text is the
/// location of its reference, because that text has no position of its own; a parameter entity
/// that is referenced while its own replacement text is open, directly or through others, is recursion (<c>XML0020</c>,
/// WFC No Recursion, checked before the depth limit); an IGNORE section must end in the text that opened it; the external
/// subset and an external parameter entity are read through a window that is refilled chunk by chunk whenever a scanner
/// reaches its end, so no external entity is buffered completely (design #122, D9 rule 5) and the end of a unit is found by
/// parsing it, not by a scan of the raw text (#699); one unit of a subset or of an external parameter entity between
/// declarations (a declaration, a comment, a processing instruction, a conditional section opener, a reference) is bounded
/// by <c>MaxDoctypeLength</c> (<c>XML1115</c>), whereas an external parameter entity that is included inside a declaration
/// or an entity value is bounded by the expansion budget (<c>MaxEntityExpansionCharacters</c>, <c>XML1109</c>) only; a
/// literal cannot continue across the end of an included entity; the number of declarations is bounded by <c>MaxDeclarations</c> (<c>XML1119</c>), counted over both
/// subsets and every parsed replacement text; the first declaration of an element, attribute, entity, or notation binds, so the declarations of
/// the internal subset win over the external ones, and later ones are ignored without a report; an error is reported at the
/// document type declaration, not at the offending offset; a public or system identifier that is present but empty reads
/// as absent.
/// </remarks>
internal sealed partial class DtdSubsetParser
{
    private readonly DtdDeclarationBuilder _builder;
    private readonly XmlReaderLimits _limits;
    private readonly ExternalSubsetReader? _external;
    private readonly NameEdition _nameEdition;
    private string _text = string.Empty;
    private int _pos;
    private readonly int _maxDeclarations;
    private long _expanded;
    private int _declarations;
    private XmlErrorCode? _error;

    // XML 1.0 (Fifth Edition) 5.1: set once a parameter-entity reference is skipped because its external text is not read;
    // entity and attribute-list declarations after it are checked but not recorded, unless the document is standalone.
    private readonly bool _standalone;
    private readonly bool _documentXml11;
    private bool _unreadReference;

    // Locations and parse-time facts are recorded only when the validating pipeline asks for them (design #122, D4).
    private readonly bool _record;
    private DtdTextCursor _cursor = new(null, 1, 1);

    // The text and the location where the unit that is parsed starts: a declaration or a conditional section opener.
    private DtdTextCursor _unitCursor = new(null, 1, 1);
    private DocumentLocation _unitLocation;

    // The openers of the INCLUDE sections that are open, with whether their nesting fact is already recorded.
    private readonly List<(DtdTextCursor Cursor, DocumentLocation Location, bool Reported)> _sections = [];

    private DtdSubsetParser(
        DtdDeclarationBuilder builder,
        XmlReaderLimits limits,
        ExternalSubsetReader? external,
        NameEdition nameEdition,
        bool standalone,
        bool xml11
    )
    {
        _standalone = standalone;
        _documentXml11 = xml11;
        _nameEdition = nameEdition;
        _builder = builder;
        _limits = limits;
        _external = external;
        _record = builder.RecordAnomalies;
        _maxDeclarations = external?.MaxDeclarations ?? DtdValidationLimits.Default.MaxDeclarations;
    }

    /// <summary>Parses the internal subset of a document type declaration.</summary>
    /// <param name="doctype">The declaration; an absent identifier is empty.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="declarations">The model, <see langword="null"/> when the subset is not well formed.</param>
    /// <returns><see langword="null"/> when the subset is well formed, otherwise the error code.</returns>
    internal static XmlErrorCode? Parse(
        in XmlDoctypeInfo doctype,
        XmlReaderLimits limits,
        out DtdDeclarations? declarations
    ) => Parse(in doctype, limits, null, null, out declarations);

    /// <summary>Parses the internal subset and, when <paramref name="external"/> is set, the external subset of a document type declaration with the Fifth Edition name rules.</summary>
    /// <param name="doctype">The declaration; an absent identifier is empty.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="external">The reader of external text, <see langword="null"/> to leave the external subset and the external parameter entities unread.</param>
    /// <param name="baseUri">The absolute base URI of the document, or <see langword="null"/>.</param>
    /// <param name="declarations">The model, <see langword="null"/> when a subset is not well formed.</param>
    /// <returns><see langword="null"/> when the subsets are well formed, otherwise the error code.</returns>
    internal static XmlErrorCode? Parse(
        in XmlDoctypeInfo doctype,
        XmlReaderLimits limits,
        ExternalSubsetReader? external,
        string? baseUri,
        out DtdDeclarations? declarations
    ) => Parse(in doctype, limits, external, baseUri, NameEdition.Xml10FifthEdition, out declarations);

    /// <summary>Parses the internal subset and, when <paramref name="external"/> is set, the external subset of a document type declaration.</summary>
    /// <param name="doctype">The declaration; an absent identifier is empty.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="external">The reader of external text, <see langword="null"/> to leave the external subset and the external parameter entities unread.</param>
    /// <param name="baseUri">The absolute base URI of the document, or <see langword="null"/>.</param>
    /// <param name="nameEdition">The XML 1.0 edition whose name rules apply.</param>
    /// <param name="declarations">The model, <see langword="null"/> when a subset is not well formed.</param>
    /// <param name="recordFacts"><see langword="true"/> to record the location of each declaration and the parse-time facts of design #122, D4 (#608).</param>
    /// <param name="subsetStart">The position of the first character of the internal subset in the document; the default value reads as line 1, column 1.</param>
    /// <param name="standalone"><see langword="true"/> when the XML declaration says <c>standalone="yes"</c>; declarations after an unread parameter-entity reference are then still processed (XML 1.0 5.1).</param>
    /// <param name="xml11"><see langword="true"/> when the XML declaration says version <c>1.1</c>: the internal subset then has the line ends of section 2.11 of XML 1.1, and the external subset has the version of the document.</param>
    /// <returns><see langword="null"/> when the subsets are well formed, otherwise the error code.</returns>
    internal static XmlErrorCode? Parse(
        in XmlDoctypeInfo doctype,
        XmlReaderLimits limits,
        ExternalSubsetReader? external,
        string? baseUri,
        NameEdition nameEdition,
        out DtdDeclarations? declarations,
        bool recordFacts = false,
        XmlPosition subsetStart = default,
        bool standalone = false,
        bool xml11 = false
    )
    {
        ArgumentNullException.ThrowIfNull(limits);

        var name = doctype.Name.ToString();
        var publicId = NullIfEmpty(doctype.PublicId);
        var systemId = NullIfEmpty(doctype.SystemId);
        var builder = new DtdDeclarationBuilder(name, publicId, systemId, recordFacts);
        var parser = new DtdSubsetParser(builder, limits, external, nameEdition, standalone, xml11);
        if (
            !parser.ParseSequence(
                xml11 ? NormalizeLineEnds11(doctype.InternalSubset.ToString()) : doctype.InternalSubset.ToString(),
                0,
                inExternal: false,
                baseUri,
                null,
                new DtdTextCursor(
                    baseUri,
                    subsetStart.Line == 0 ? 1 : subsetStart.Line,
                    subsetStart.Line == 0 ? 1 : subsetStart.Column
                )
            )
            || (
                external is not null
                && systemId is not null
                && !parser.ParseExternalSubset(name, publicId, systemId, baseUri)
            )
        )
        {
            declarations = null;
            return parser._error;
        }

        declarations = builder.Build();
        return null;
    }

    private static string? NullIfEmpty(ReadOnlySpan<char> value) => value.IsEmpty ? null : value.ToString();

    // Parses `text` as a sequence of declarations (the subset itself, or the replacement text of a parameter entity) that
    // continues the context of the caller.
    private bool ParseSequence(string text, int depth, DtdTextCursor cursor) =>
        ParseSequence(text, depth, _inExternal, _baseUri, null, cursor);

    // Parses `text` as a sequence of complete declarations; `inExternal` tells whether it is external text. The text of
    // `source` follows `text` in chunks: the window holds the unit that is parsed and is refilled from the source.
    private bool ParseSequence(
        string text,
        int depth,
        bool inExternal,
        string? baseUri,
        ExternalSubsetText? source,
        DtdTextCursor cursor
    )
    {
        var saved = SaveContext();
        _cursor = cursor;
        _text = text;
        _pos = 0;
        _depth = depth;
        _inExternal = inExternal;
        _baseUri = baseUri;
        _frameBase = _frames.Count;
        _sectionDepth = 0;
        _source = source;
        _discarded = 0;
        _unitFrom = -1;
        var ok = ParseDeclarations() && _error is null && (_sectionDepth == 0 || Fail(XmlErrorCodes.XML0011));
        CloseFrames();
        RestoreContext(saved);

        return ok;
    }

    private bool ParseDeclarations()
    {
        while (true)
        {
            _unitFrom = -1;
            _ = SkipPlainSpaces();
            if (_error is not null)
            {
                return false;
            }

            if (_pos >= _text.Length)
            {
                if (PopFrame())
                {
                    continue;
                }

                return true;
            }

            if (_frames.Count == _frameBase)
            {
                _unitFrom = _discarded + _pos;
            }

            if (_record)
            {
                _unitCursor = _cursor;
                _unitLocation = Here();
            }

            var ok = _text[_pos] switch
            {
                '%' => ParseReference(),
                _ when Match("<!--") => SkipComment(),
                _ when Match("<?") => SkipInstruction(),
                _ when Match("<!ELEMENT") => ParseElement(),
                _ when Match("<!ATTLIST") => ParseAttlist(),
                _ when Match("<!ENTITY") => ParseEntity(),
                _ when Match("<!NOTATION") => ParseNotation(),
                _ when _inExternal && Match("<![") => ParseConditionalSection(),
                _ when _inExternal && _sectionDepth > 0 && Match("]]>") => CloseSection(),
                _ => Fail(XmlErrorCodes.XML0011),
            };
            if (!ok)
            {
                return false;
            }
        }
    }

    // Production 69 between declarations: the replacement text is included as a sequence of complete declarations.
    private bool ParseReference()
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
            // Without an external subset the entity cannot be declared elsewhere (WFC Entity Declared).
            if (_inExternal || _builder.HasExternalSubset)
            {
                _builder.AddUndeclaredParameterEntityReference(name, at);
            }

            return _inExternal || _builder.HasExternalSubset || Fail(XmlErrorCodes.XML0008);
        }

        // An external entity is skipped when no reader is given: the external text is not read.
        if (entity.Value is null && _external is null)
        {
            _unreadReference = true;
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

        _open.Add(entity);
        var ok = ParseEntityText(entity, at);
        _open.RemoveAt(_open.Count - 1);

        return ok;
    }

    // Section 5.1: after an unread parameter-entity reference the entity and attribute-list declarations are not processed.
    private bool IgnoresDeclarations => _unreadReference && !_standalone;

    private bool ParseEntityText(DtdEntityDeclaration entity, DocumentLocation at)
    {
        if (entity.Value is not null)
        {
            return Charge(entity.Value.Length)
                ? ParseSequence(
                    entity.Value,
                    Nesting + 1,
                    new DtdTextCursor(at.Source, at.Line, at.Column, pinned: true)
                )
                : Fail(XmlErrorCodes.XML1109);
        }

        ExternalSubsetText? opened = null;
        try
        {
            return TryOpen(entity, out opened)
                && ParseSequence(
                    string.Empty,
                    Nesting + 1,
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

    // Production 15; `<!--` is consumed.
    private bool SkipComment()
    {
        var end = Find("--", 0);
        if (end < 0 || !Have(end + 3))
        {
            return Fail(XmlErrorCodes.XML0011);
        }

        if (_text[_pos + end + 2] != '>')
        {
            return Fail(XmlErrorCodes.XML0014);
        }

        _pos += end + 3;
        return true;
    }

    // Production 16; `<?` is consumed.
    private bool SkipInstruction()
    {
        if (!ScanName(out var target))
        {
            return false;
        }

        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(XmlErrorCodes.XML0015);
        }

        var end = Find("?>", 0);
        if (end < 0 || (end > 0 && !IsSpace(_text[_pos])))
        {
            return Fail(XmlErrorCodes.XML0011);
        }

        _pos += end + 2;
        return true;
    }

    // The end of every declaration: optional white space and `>`.
    private bool ExpectClose()
    {
        _ = SkipSpaces();
        if (Current('>'))
        {
            CheckDeclarationClose();
            _pos++;
            return true;
        }

        return FailHere();
    }

    // The location of the position, default when locations are not recorded.
    private DocumentLocation Here() => _record ? _cursor.Locate(_text, _pos) : default;

    // The text and the location of the position, for a group.
    private (DtdTextCursor Cursor, DocumentLocation Location) Opener() => (_cursor, Here());

    // Proper Declaration/PE Nesting (section 2.8): the declaration ends in another text than it started in.
    private void CheckDeclarationClose()
    {
        if (_record && !ReferenceEquals(_unitCursor, _cursor))
        {
            _builder.AddAnomaly(DtdAnomalyKind.DeclarationNesting, _unitLocation);
        }
    }

    // Proper Group/PE Nesting (section 3.2.1): the group ends in another text than it started in.
    private void CheckGroupClose((DtdTextCursor Cursor, DocumentLocation Location) opener)
    {
        if (_record && !ReferenceEquals(opener.Cursor, _cursor))
        {
            _builder.AddAnomaly(DtdAnomalyKind.GroupNesting, opener.Location);
        }
    }
}
