namespace NetEvolve.Schemas.Xml.Contracts;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>Immutable reader options; they carry no validation settings (DTD validation is XML-60).</summary>
public sealed class XmlReaderOptions
{
    private bool _dtdProcessing;
    private XmlNameTable? _nameTable;
    private XmlReaderLimits _limits = XmlReaderLimits.Default;
    private DtdValidationOptions? _externalAccess;
    private string? _baseUri;
    private bool _xml11Processing;
    private bool _xmlId;

    // The two internal switches share one byte: a fifth bool field pushes the options object over its next 8-byte step.
    private byte _internalSwitches;
    private NameEdition _nameEdition = NameEdition.Xml10FifthEdition;
    private Func<string, Encoding?>? _encodingResolver;

    private const byte RecordDeclarationFactsBit = 1;
    private const byte ReferencePathBit = 2;

    private XmlReaderOptions() { }

    private static byte SetBit(byte bits, byte bit, bool value) => (byte)(value ? bits | bit : bits & ~bit);

    /// <summary>Gets the default options: <see cref="XmlReaderLimits.Default"/> and a library-owned name table per document.</summary>
    public static XmlReaderOptions Default { get; } = new();

    /// <summary>Gets the limits.</summary>
    public XmlReaderLimits Limits => _limits;

    /// <summary>Gets the caller-supplied name table shared across documents, <see langword="null"/> for a library-owned table per document.</summary>
    public XmlNameTable? NameTable => _nameTable;

    /// <summary>Gets a value indicating whether a document type declaration is processed; <see langword="false"/> by default, which rejects it with <see cref="XmlErrorCodes.XML2001"/>.</summary>
    /// <remarks>
    /// With the option on, references to the internal general entities of the document type declaration are expanded in
    /// content and in attribute values, bounded by <see cref="XmlReaderLimits.MaxEntityExpansionCharacters"/> and
    /// <see cref="XmlReaderLimits.MaxEntityDepth"/>. Limitations: only the declarations of the internal subset are parsed
    /// (XML-14) unless <see cref="ExternalAccess"/> is set, which also reads the external subset and the
    /// external parameter entities (XML-20) and the external general entities that content references (XML-62); without
    /// it a reference to an external parsed entity in content is <see cref="XmlErrorCodes.XML2002"/>, and in an attribute value it is
    /// always <see cref="XmlErrorCodes.XML0022"/>; an undeclared entity is skipped, not an
    /// error, when an external subset or a parameter-entity reference could have declared it (section 4.1). The attribute
    /// definitions of the declaration apply while reading (XML-16): a defaulted or fixed attribute is added to the elements that
    /// omit it, the value of an attribute with a declared type other than CDATA is trimmed and its runs of spaces are collapsed
    /// (section 3.3.3), and a defaulted namespace declaration binds its prefix; the value length limit is checked before that
    /// collapse, and a default is expanded where it is applied. The nodes
    /// that come from an external entity report the document URI as their base URI, not the URI of the entity (#730).
    /// </remarks>
    public bool DtdProcessing => _dtdProcessing;

    /// <summary>Gets a value indicating whether the <c>xml:id</c> attribute has the ID type (xml:id Version 1.0); <see langword="false"/> by default.</summary>
    /// <remarks>
    /// Independent of <see cref="DtdProcessing"/>. With the option on, the value of an <c>xml:id</c> attribute is normalized as an ID
    /// (section 3.3.3), the tree reports <see cref="Dtd.Model.DtdAttributeType.Id"/> for it, and a value that is not an NCName
    /// (<see cref="XmlErrorCodes.XML8001"/>) or that repeats an earlier <c>xml:id</c> value (<see cref="XmlErrorCodes.XML8002"/>) stops the read.
    /// An <c>xml:id</c> attribute that the document type declaration declares as ID is left to the DTD ID checks, so nothing is reported twice.
    /// A declaration as any other type (for example CDATA or NMTOKEN) is overridden: the attribute is treated as ID.
    /// </remarks>
    public bool XmlId => _xmlId;

    /// <summary>Gets the XML 1.0 edition whose name rules apply to the names of the document and of the document type declaration; <see cref="NameEdition.Xml10FifthEdition"/> by default.</summary>
    /// <remarks>
    /// <see cref="NameEdition.Xml10SecondEdition"/> selects the closed name classes of XML 1.0 editions one to four (Appendix B), which are narrower than the
    /// Fifth Edition ranges: element, attribute, processing instruction target, entity, and notation names, and the names and name tokens of the
    /// declarations, must match them. The check of name tokens in attribute values by the DTD validation is not affected.
    /// </remarks>
    public NameEdition NameEdition => _nameEdition;

    /// <summary>Gets the hook that maps the name of a declared encoding to an encoding; <see langword="null"/> for none, which is the default.</summary>
    /// <remarks>
    /// Built in are UTF-8, UTF-16, US-ASCII, ISO-8859-1, UCS-4 (UTF-32) and the EBCDIC code pages IBM037, IBM500 and IBM1047;
    /// the hook is not consulted for these names. For any other name in the <c>encoding</c> pseudo-attribute of the XML declaration the
    /// hook is called with the name as written; a returned encoding decodes the document strictly (a malformed
    /// byte sequence is <see cref="XmlErrorCodes.XML4003"/>), and <see langword="null"/> keeps <see cref="XmlErrorCodes.XML4001"/>. The
    /// returned encoding must be ASCII-compatible or EBCDIC, because the declaration is read before the hook is asked; a name that
    /// contradicts the detected family or a byte order mark is <see cref="XmlErrorCodes.XML4002"/>. Limitation: the hook applies to
    /// the document, not to external entities, which decode only the built-in names.
    /// </remarks>
    public Func<string, Encoding?>? EncodingResolver => _encodingResolver;

    /// <summary>Gets the options of external access to the external subset and the external parameter entities; <see langword="null"/> when they are not read.</summary>
    /// <remarks>
    /// Additive and opt-in; the default of <see cref="DtdProcessing"/> is unchanged. It takes effect only with
    /// <see cref="DtdProcessing"/>. With options (even <see cref="DtdValidationOptions.Default"/>) a document type
    /// declaration with a system identifier requests the external subset through the resolver gate: a kind whose flag is off
    /// is refused with <see cref="XmlErrorCodes.XML2002"/> without a resolver call. Without options the external subset and
    /// the external parameter entities are skipped, as before.
    /// </remarks>
    public DtdValidationOptions? ExternalAccess => _externalAccess;

    /// <summary>Gets the absolute base URI of the document, against which a relative system identifier of the document type declaration resolves; <see langword="null"/> when unknown.</summary>
#pragma warning disable CA1056 // URIs are strings, like ResourceRequest.BaseUri (#103).
    public string? BaseUri => _baseUri;
#pragma warning restore CA1056

    /// <summary>Gets a value indicating whether XML 1.1 is processed; <see langword="false"/> by default, which rejects the version <c>1.1</c> in the XML declaration with <see cref="XmlErrorCodes.XML0010"/>.</summary>
    /// <remarks>
    /// With the option on, the declaration <c>version="1.1"</c> is accepted and the document reports <see cref="XmlTree.Version"/>
    /// <c>1.1</c>; every other version except <c>1.0</c> is still <see cref="XmlErrorCodes.XML0010"/>. A U+0085 or U+2028 inside the
    /// XML declaration is <see cref="XmlErrorCodes.XML0002"/> (XML 1.1, section 2.11). The content of a version 1.1 document
    /// is read by the XML 1.1 rules (line ends, restricted characters, character references, entity versions); prefix undeclaring (<c>xmlns:p=""</c>) of Namespaces in XML 1.1 is accepted, IRI namespace names are accepted (namespace names are not checked as URI references).
    /// </remarks>
    public bool Xml11Processing => _xml11Processing;

    /// <summary>Gets a value indicating whether the declaration parser records the location of each declaration and the parse-time facts of design #122, D4.</summary>
    /// <remarks>Internal; the validating pipeline asks for them (#608). Off by default, so a plain read does not pay for them. Takes effect only with <see cref="DtdProcessing"/>.</remarks>
    internal bool RecordDeclarationFacts => (_internalSwitches & RecordDeclarationFactsBit) != 0;

    /// <summary>Returns a copy with another <see cref="RecordDeclarationFacts"/>.</summary>
    /// <param name="value"><see langword="true"/> to record locations and parse-time facts.</param>
    /// <returns>The new options.</returns>
    internal XmlReaderOptions WithRecordDeclarationFacts(bool value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._internalSwitches = SetBit(copy._internalSwitches, RecordDeclarationFactsBit, value);

        return copy;
    }

    /// <summary>Gets a value indicating whether the parser is held on its reference path (#2457).</summary>
    /// <remarks>Internal; the differential tests read every input once with the option on and once with it off and compare the two runs. Off by default.</remarks>
    internal bool ReferencePath => (_internalSwitches & ReferencePathBit) != 0;

    /// <summary>Returns a copy with another <see cref="ReferencePath"/>.</summary>
    /// <param name="value"><see langword="true"/> to hold the parser on its reference path.</param>
    /// <returns>The new options.</returns>
    internal XmlReaderOptions WithReferencePath(bool value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._internalSwitches = SetBit(copy._internalSwitches, ReferencePathBit, value);

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="Xml11Processing"/>.</summary>
    /// <param name="value"><see langword="true"/> to accept the version <c>1.1</c>.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithXml11Processing(bool value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._xml11Processing = value;

        return copy;
    }

    /// <summary>Returns a copy with other <see cref="ExternalAccess"/>.</summary>
    /// <param name="value">The options, <see langword="null"/> to leave the external subset unread.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithExternalAccess(DtdValidationOptions? value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._externalAccess = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="BaseUri"/>.</summary>
    /// <param name="value">The base URI, <see langword="null"/> when unknown.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithBaseUri(string? value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._baseUri = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="EncodingResolver"/>.</summary>
    /// <param name="value">The hook, <see langword="null"/> for none.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithEncodingResolver(Func<string, Encoding?>? value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._encodingResolver = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="XmlId"/>.</summary>
    /// <param name="value"><see langword="true"/> to give <c>xml:id</c> attributes the ID type.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithXmlId(bool value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._xmlId = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="NameEdition"/>.</summary>
    /// <param name="value">The edition whose name rules apply.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithNameEdition(NameEdition value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._nameEdition = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="DtdProcessing"/>.</summary>
    /// <param name="value"><see langword="true"/> to parse the internal subset of a document type declaration.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithDtdProcessing(bool value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._dtdProcessing = value;

        return copy;
    }

    /// <summary>Returns a copy with other <see cref="Limits"/>.</summary>
    /// <param name="value">The new limits.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithLimits(XmlReaderLimits value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._limits = value;

        return copy;
    }

    /// <summary>Returns a copy with another <see cref="NameTable"/>.</summary>
    /// <param name="value">The new table, <see langword="null"/> for a library-owned table per document.</param>
    /// <returns>The new options.</returns>
    public XmlReaderOptions WithNameTable(XmlNameTable? value)
    {
        var copy = (XmlReaderOptions)MemberwiseClone();
        copy._nameTable = value;

        return copy;
    }
}
