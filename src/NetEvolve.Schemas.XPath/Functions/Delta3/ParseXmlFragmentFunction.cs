namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Functions.Documents;

/// <summary>
/// <c>fn:parse-xml-fragment</c> (Functions and Operators 3.1, 14.9.2): the string parsed as the content of an element, so it may hold
/// several top-level elements, text, comments, and processing instructions, or nothing; the result is a document node that has these as
/// children and the static base URI. A leading text declaration (with an encoding, without standalone) is accepted and ignored; any other XML declaration is FODC0006.
/// </summary>
/// <remarks>
/// The string is wrapped in a dummy element, parsed, and its content is copied below a new document node, so the XML package needs no
/// fragment mode. A string that closes the dummy element early leaves a document with more than one root, which does not parse.
/// </remarks>
internal sealed class ParseXmlFragmentFunction : XmlTextFunction
{
    /// <summary>Initializes a new instance of the <see cref="ParseXmlFragmentFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public ParseXmlFragmentFunction(StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(false, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="ParseXmlFragmentFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    /// <param name="version40"><see langword="true"/> for the one-argument form of XPath 4.0, which takes binary input; the two-argument form is one.</param>
    public ParseXmlFragmentFunction(
        bool withOptions,
        StaticBase staticBaseUri = default,
        XmlReaderOptions? options = null,
        bool version40 = false
    )
        : base("parse-xml-fragment", withOptions, version40, staticBaseUri, options) { }

    /// <inheritdoc />
    protected override DocumentOptionsOf OptionsOf => DocumentOptionsOf.ParseXmlFragment;

    /// <inheritdoc />
    /// <remarks>An external general parsed entity holds no document type declaration, so under XPath 4.0 no external resource is ever requested.</remarks>
    protected override bool ReadsExternalResources => false;

    /// <inheritdoc />
    protected override XmlDocumentTree ParseBinary(
        ReadOnlyMemory<byte> content,
        XmlReaderOptions options,
        string? baseUri
    ) =>
        // The encoding is detected as for fn:unparsed-text: a byte order mark, else UTF-8.
        TextDecoding.TryDecode(content, null, false, out var text, out _)
            ? Parse(text, options, baseUri)
            : throw new XmlParseException("The octets are not a well-formed external parsed entity.");

    /// <inheritdoc />
    protected override XmlDocumentTree Parse(string text, XmlReaderOptions options, string? baseUri)
    {
        var wrapped = $"<w>{WithoutDeclaration(text)}</w>";
        var parsed = XmlDocumentLoader.LoadFromMemoryWithBaseUri(wrapped.AsMemory(), options, baseUri);

        using var builder = new XmlTreeBuilder(trackPositions: false) { BaseUriString = baseUri };
        builder.StartDocument(default);
        for (var child = parsed.Document.FirstChild.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            XmlTreePump.Pump(child, builder);
        }

        builder.EndDocument();
        return builder.Complete();
    }

    private static string WithoutDeclaration(string text)
    {
        if (
            text.StartsWith("<?xml", StringComparison.Ordinal)
            && text.Length > 5
            && char.IsWhiteSpace(text[5])
            && text.IndexOf("?>", StringComparison.Ordinal) is var end
            && end > 0
        )
        {
            // A text declaration needs an encoding and has no standalone (XML 1.0, 4.3.1); any other one stays and fails as a reserved processing instruction.
            var declaration = text.Substring(0, end);
            var isTextDeclaration =
                declaration.Contains("encoding", StringComparison.Ordinal)
                && !declaration.Contains("standalone", StringComparison.Ordinal);
            return isTextDeclaration ? text.Substring(end + 2) : text;
        }

        return text;
    }
}
