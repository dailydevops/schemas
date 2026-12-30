namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// <c>fn:parse-xml</c> (Functions and Operators 3.1, 14.9.1; XPath 4.0 adds the option map and binary input): the string parsed as a well-formed document with one document element;
/// the result is a document node that has the static base URI as its base URI and no document URI. Anything else, a fragment of several elements included, is FODC0006.
/// </summary>
internal sealed class ParseXmlFunction : XmlTextFunction
{
    /// <summary>Initializes a new instance of the <see cref="ParseXmlFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public ParseXmlFunction(StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(false, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="ParseXmlFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    /// <param name="version40"><see langword="true"/> for the one-argument form of XPath 4.0, which takes binary input and is secure by default; the two-argument form is one.</param>
    public ParseXmlFunction(
        bool withOptions,
        StaticBase staticBaseUri = default,
        XmlReaderOptions? options = null,
        bool version40 = false
    )
        : base("parse-xml", withOptions, version40, staticBaseUri, options) { }

    /// <inheritdoc />
    protected override DocumentOptionsOf OptionsOf => DocumentOptionsOf.ParseXml;

    /// <inheritdoc />
    protected override bool ReadsExternalResources => true;

    /// <inheritdoc />
    protected override XmlDocumentTree Parse(string text, XmlReaderOptions options, string? baseUri) =>
        XmlDocumentLoader.LoadFromMemoryWithBaseUri(text.AsMemory(), options, baseUri);

    /// <inheritdoc />
    protected override XmlDocumentTree ParseBinary(
        ReadOnlyMemory<byte> content,
        XmlReaderOptions options,
        string? baseUri
    ) => XmlDocumentLoader.LoadFromMemoryWithBaseUri(content, options, baseUri);
}
