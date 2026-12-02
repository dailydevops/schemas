namespace NetEvolve.Schemas.Xml.Datatypes.Uri;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Strings;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The built-in <c>anyURI</c> type (XSD 1.1 Part 2, section 3.3.17; XSD 1.0 Part 2, anyURI): an <see cref="XsdString"/> with
/// whitespace collapse and no <see cref="System.Uri"/>. The versions differ in <see cref="Basis"/> only.
/// </summary>
/// <remarks>
/// Limitation: the default check is lax in both versions: every string of XML <c>Char</c> is accepted, so a malformed reference
/// such as <c>http://[</c> validates. <see cref="AnyUriGrammar.Strict"/> checks the RFC 3987 <c>IRI-reference</c> grammar in XSD 1.1
/// (#411); strict XSD 1.0 (RFC 2396) is not implemented (#412). The
/// descriptor has no base type, because a primitive descriptor does not take one.
/// </remarks>
public sealed class AnyUriDescriptor : IDatatypeDescriptor<XsdString>, IFixedFacetSource
{
    private readonly AtomicDescriptor<XsdString> _inner;

    /// <summary>Initializes a new instance of the <see cref="AnyUriDescriptor"/> class.</summary>
    /// <param name="version">The XSD version whose rules apply.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public AnyUriDescriptor(XsdVersion version)
        : this(version, AnyUriGrammar.Lax) { }

    /// <summary>Initializes a new instance of the <see cref="AnyUriDescriptor"/> class with an explicit strictness.</summary>
    /// <param name="version">The XSD version whose rules apply.</param>
    /// <param name="grammar">
    /// <see cref="AnyUriGrammar.Lax"/> accepts every string of XML <c>Char</c>; <see cref="AnyUriGrammar.Strict"/> checks the
    /// RFC 3987 <c>IRI-reference</c> grammar (XSD 1.1).
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> or <paramref name="grammar"/> is not a defined value.</exception>
    /// <exception cref="NotSupportedException"><paramref name="grammar"/> is <see cref="AnyUriGrammar.Strict"/> and <paramref name="version"/> is <see cref="XsdVersion.V10"/>; the RFC 2396 checker is not implemented yet (#412).</exception>
    public AnyUriDescriptor(XsdVersion version, AnyUriGrammar grammar)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)grammar, (int)AnyUriGrammar.Lax);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)grammar, (int)AnyUriGrammar.Strict);

        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        if (grammar == AnyUriGrammar.Strict && version == XsdVersion.V10)
        {
            throw new NotSupportedException("The strict RFC 2396 check of anyURI is not implemented (#412).");
        }

        _inner = new("anyURI", version, new AnyUriMapping(grammar == AnyUriGrammar.Strict));
        Basis = version == XsdVersion.V10 ? AnyUriBasis.Rfc2396 : AnyUriBasis.Rfc3987;
        Grammar = grammar;
    }

    /// <summary>Gets the specification that defines the lexical space in this version.</summary>
    public AnyUriBasis Basis { get; }

    /// <summary>Gets the strictness of the lexical check.</summary>
    public AnyUriGrammar Grammar { get; }

    /// <inheritdoc />
    public string Name => _inner.Name;

    /// <inheritdoc />
    public DatatypeVariety Variety => _inner.Variety;

    /// <inheritdoc />
    public IDatatypeDescriptor? BaseType => _inner.BaseType;

    /// <inheritdoc />
    public XsdVersion LexicalMode => _inner.LexicalMode;

    /// <inheritdoc />
    public bool IsOrdered => _inner.IsOrdered;

    /// <inheritdoc />
    public IReadOnlyList<IFacet> Facets => _inner.Facets;

    /// <inheritdoc />
    public FacetKindSet FixedFacets => _inner.FixedFacets;

    /// <inheritdoc />
    public ValidationResult Validate(ReadOnlySpan<char> lexical) => _inner.Validate(lexical);

    /// <inheritdoc />
    public ParseResult<XsdString> Parse(ReadOnlySpan<char> lexical) => _inner.Parse(lexical);

    /// <inheritdoc />
    public XsdOrder Compare(in XsdString a, in XsdString b) => _inner.Compare(in a, in b);

    /// <inheritdoc />
    public bool IsIdentical(in XsdString a, in XsdString b) => _inner.IsIdentical(in a, in b);

    private sealed class AnyUriMapping(bool strict) : ILexicalMapping<XsdString>
    {
        public WhitespaceMode Whitespace => WhitespaceMode.Collapse;

        public bool IsOrdered => false;

        public DatatypeError Check(ReadOnlySpan<char> normalized, XsdVersion version, out int errorOffset)
        {
            errorOffset = XmlCharClass.IndexOfNonChar(normalized);
            if (errorOffset >= 0)
            {
                return DatatypeError.InvalidCharacter;
            }

            errorOffset = strict ? IriReferenceChecker.IndexOfInvalid(normalized) : -1;
            if (errorOffset >= 0)
            {
                return DatatypeError.InvalidLexicalForm;
            }

            errorOffset = 0;
            return DatatypeError.None;
        }

        public XsdString Map(ReadOnlySpan<char> normalized, WhitespaceMode mode, XsdVersion version) =>
            new(new TextRange(0, normalized.Length), mode);

        // Values are views; equality needs the spans and lives on XsdString.
        public XsdOrder Compare(in XsdString a, in XsdString b, XsdVersion version) => XsdOrder.Incomparable;

        public bool IsIdentical(in XsdString a, in XsdString b, XsdVersion version) => false;
    }
}
