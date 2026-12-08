namespace NetEvolve.Schemas.Xml.Dtd.Declarations;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Attributes;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The doctype seam of the reader with DTD processing enabled: it parses the internal subset into a model and, when the
/// options of external access are given, the external subset and the external parameter entities. It also answers the
/// attribute definitions of an element type (<see cref="IXmlAttributeDeclarations"/>, XML-16) from the model it parsed.
/// </summary>
internal sealed class DtdDoctypeHandler : IXmlDoctypeHandler, IXmlDoctypeOrigin, IXmlAttributeDeclarations
{
    private readonly XmlReaderLimits _limits;
    private readonly ExternalSubsetReader? _external;
    private readonly string? _baseUri;
    private readonly NameEdition _nameEdition;
    private readonly bool _recordFacts;
    private bool _xml11;
    private DtdAttributeTable? _attributes;

    internal DtdDoctypeHandler(XmlReaderLimits limits, NameEdition nameEdition = NameEdition.Xml10FifthEdition)
    {
        ArgumentNullException.ThrowIfNull(limits);

        _limits = limits;
        _nameEdition = nameEdition;
    }

    /// <summary>Initializes a new instance of the <see cref="DtdDoctypeHandler"/> class that reads the external subset.</summary>
    /// <param name="limits">The limits.</param>
    /// <param name="options">The options of external access, <see langword="null"/> to leave the external subset unread.</param>
    /// <param name="baseUri">The absolute base URI of the document, or <see langword="null"/>.</param>
    /// <param name="nameEdition">The XML 1.0 edition whose name rules apply.</param>
    /// <param name="recordFacts"><see langword="true"/> to record the location of each declaration and the parse-time facts (#608).</param>
    internal DtdDoctypeHandler(
        XmlReaderLimits limits,
        DtdValidationOptions? options,
        string? baseUri,
        NameEdition nameEdition = NameEdition.Xml10FifthEdition,
        bool recordFacts = false
    )
        : this(limits, nameEdition)
    {
        _recordFacts = recordFacts;
        _external = options is null ? null : new ExternalSubsetReader(options, limits);
        _baseUri = baseUri;
    }

    /// <summary>Gets the reader of the external entities, <see langword="null"/> when the options of external access are not given.</summary>
    internal ExternalSubsetReader? External => _external;

    /// <summary>Gets or sets the token of the read that is running; the external loads observe it. It has no effect without external access.</summary>
    internal CancellationToken Token
    {
        get => _external?.Loader.Token ?? default;
        set
        {
            if (_external is { } external)
            {
                external.Loader.Token = value;
            }
        }
    }

    /// <summary>Gets the absolute base URI of the document, <see langword="null"/> when it is not known.</summary>
    internal string? BaseUri => _baseUri;

    /// <summary>Gets the declarations of the last accepted document type declaration, <see langword="null"/> before one was read or after an error.</summary>
    internal DtdDeclarations? Declarations { get; private set; }

    /// <inheritdoc />
    public DtdElementAttributes? Find(ReadOnlySpan<char> elementName) =>
        (_attributes ??= new DtdAttributeTable(this)).Find(elementName);

    /// <inheritdoc />
    public bool RecordsLocations => _recordFacts;

    /// <inheritdoc />
    public XmlPosition SubsetStart { private get; set; }

    /// <summary>Sets whether the XML declaration of the document says <c>standalone="yes"</c>; read by the next <see cref="Handle"/>.</summary>
    internal bool Standalone { private get; set; }

    /// <summary>Sets whether the XML declaration of the document says version <c>1.1</c>; read by the next <see cref="Handle"/>. The internal and the external subset follow the version of the document entity (XML 1.1, section 4.3.4), and it bounds the version of the external entities.</summary>
    internal bool Xml11
    {
        private get => _xml11;
        set
        {
            _xml11 = value;
            if (_external is { } external)
            {
                external.Loader.DocumentIsXml11 = value;
            }
        }
    }

    /// <inheritdoc />
    public XmlErrorCode? Handle(in XmlDoctypeInfo doctype)
    {
        var error = DtdSubsetParser.Parse(
            in doctype,
            _limits,
            _external,
            _baseUri,
            _nameEdition,
            out var declarations,
            _recordFacts,
            SubsetStart,
            Standalone,
            Xml11
        );
        Declarations = declarations;

        // The default values of the attribute definitions are checked once the declarations are complete (XML-16); the parser
        // returns the model exactly when it returns no error.
        return error ?? DtdDefaultReferences.Validate(declarations!);
    }
}
