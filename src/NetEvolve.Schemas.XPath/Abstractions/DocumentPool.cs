namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Entry;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The document pool of one evaluation context, or of one run when the host assigns it to every context (XPath 2.0, 2.1.2, available documents; Functions and Operators 1.0, 15.5.4): the same
/// absolute URI yields the identical document node, so <c>fn:doc</c> is stable and the resolver is asked once per URI. A load that fails
/// is remembered too, so <c>fn:doc-available</c> and <c>fn:doc</c> agree. The decoded texts of the text functions are pooled the same
/// way, by URI and encoding, so <c>fn:unparsed-text-available</c> and <c>fn:unparsed-text</c> agree. The pool also counts every resolver
/// request of the context (documents and texts) against <see cref="XPathEvaluationContext.MaxExternalResources"/>.
/// </summary>
/// <remarks>
/// Limitations: the pool is kept beside the context, not in it, because the context is outside the work package; it lives exactly as
/// long as the context and survives <see cref="XPathEvaluationContext.Reset"/>. The size of a resource follows
/// <see cref="ValidationLimits.Default"/> because the evaluation limits carry none; the number of requests is set on the context. The documents are loaded with the reader
/// options of the function that asks first, and are pooled per set of load options. Not thread-safe, like the context.
/// </remarks>
internal sealed class DocumentPool
{
    private static readonly ConditionalWeakTable<XPathEvaluationContext, DocumentPool> Pools = new();

    private readonly Dictionary<string, XmlDocumentTree?> _documents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string? Text, XPathErrorCode Error)> _texts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReadOnlyMemory<byte>?> _contents = new(StringComparer.Ordinal);
    private readonly HashSet<string> _invalid = new(StringComparer.Ordinal);
    private int _requests;
    private int _limit = ValidationLimits.Default.MaxExternalResources;

    internal DocumentPool() { }

    /// <summary>
    /// Gets or sets a filter that every document gets once, right after it is loaded and before it is pooled, so the same absolute URI
    /// stays the same node (the whitespace declarations of a stylesheet, XSLT 2.0 section 4.3). <see langword="null"/> keeps the tree as loaded.
    /// </summary>
    internal Func<XmlDocumentTree, XmlDocumentTree>? Filter { get; set; }

    /// <summary>
    /// Gets or sets the scope that a document is pooled under in addition to its URI (the package that loads it, whose whitespace declarations
    /// the <see cref="Filter"/> applies); <see langword="null"/>, or an empty scope, pools by URI alone.
    /// </summary>
    internal Func<string>? Scope { get; set; }

    /// <summary>Gets or sets a value indicating whether the documents of the pool may be XML 1.1; a Schematron run sets it.</summary>
    internal bool Xml11Processing { get; set; }

    /// <summary>Gets the pool of a context, creating it on first use.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The pool.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    internal static DocumentPool For(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var pool = context.Host.Documents ?? Pools.GetValue(context, static _ => new DocumentPool());

        // The limit is read from the context at every request, so a pool that several contexts share counts against the context that asks.
        pool._limit = context.MaxExternalResources;
        return pool;
    }

    /// <summary>Counts one resolver request against the limit of external resources.</summary>
    /// <returns><see langword="false"/> when the limit is reached; the request must then not be made.</returns>
    internal bool TryReserveRequest()
    {
        if (_requests >= _limit)
        {
            return false;
        }

        _requests++;
        return true;
    }

    /// <summary>Gets the document of an absolute URI, loading it through the resolver on first use.</summary>
    /// <param name="resolver">The resolver of the context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="baseUri">The base URI that the reference was resolved against, <see langword="null"/> for none.</param>
    /// <param name="absolute">The absolute URI.</param>
    /// <param name="options">The reader options.</param>
    /// <returns>The document, <see langword="null"/> when the resource is denied, missing, too large, or not well formed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal XmlDocumentTree? GetDocument(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute,
        XmlReaderOptions options
    ) => GetDocument(resolver, reference, baseUri, absolute, options, XPathDocumentLoadOptions.Default);

    /// <summary>Gets the document of an absolute URI under the options of the load, loading it through the resolver on first use.</summary>
    /// <param name="resolver">The resolver of the context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="baseUri">The base URI that the reference was resolved against, <see langword="null"/> for none.</param>
    /// <param name="absolute">The absolute URI.</param>
    /// <param name="options">The reader options.</param>
    /// <param name="loadOptions">The options of the load; they are part of the pool key, so a tree loaded under one option set is never returned for another.</param>
    /// <returns>The document, <see langword="null"/> when the resource is denied, missing, too large, or not well formed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal XmlDocumentTree? GetDocument(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute,
        XmlReaderOptions options,
        XPathDocumentLoadOptions loadOptions
    ) => GetDocument(resolver, reference, baseUri, absolute, options, loadOptions, null, CancellationToken.None, out _);

    /// <summary>Gets the document of an absolute URI under the options of the load, validating it when the options ask for it.</summary>
    /// <param name="resolver">The resolver of the context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="baseUri">The base URI that the reference was resolved against, <see langword="null"/> for none.</param>
    /// <param name="absolute">The absolute URI.</param>
    /// <param name="options">The reader options.</param>
    /// <param name="loadOptions">The options of the load.</param>
    /// <param name="validator">The validator, <see langword="null"/> only when the options skip validation.</param>
    /// <param name="cancellationToken">The token of the evaluation.</param>
    /// <param name="invalid"><see langword="true"/> when the result is <see langword="null"/> because the document is not valid; a pooled failure stays so.</param>
    /// <returns>The document, <see langword="null"/> when the load failed.</returns>
    /// <exception cref="ArgumentNullException">An argument that is not optional is <see langword="null"/>.</exception>
    internal XmlDocumentTree? GetDocument(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute,
        XmlReaderOptions options,
        XPathDocumentLoadOptions loadOptions,
        IXPathDocumentValidator? validator,
        CancellationToken cancellationToken,
        out bool invalid
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        invalid = false;
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(absolute);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(loadOptions);

        // The key of the default options is the key of old: a scope adds a part, a non-default option set adds another.
        var key = Scope?.Invoke() is { Length: > 0 } scope ? $"{absolute}\0{scope}" : absolute;
        if (loadOptions.CacheKey is { Length: > 0 } optionsKey)
        {
            key = $"{key}\0\0{optionsKey}";
        }

        if (_documents.TryGetValue(key, out var pooled))
        {
            invalid = _invalid.Contains(key);
            return pooled;
        }

        if (!TryReserveRequest())
        {
            return null;
        }

        if (Xml11Processing)
        {
            options = options.WithXml11Processing(true);
        }

        var loaded = Load(resolver, reference, baseUri, absolute, options, loadOptions, _limit, TryReserveRequest);
        if (loaded is not null)
        {
            // Conditional leaves the whitespace to the host; none keeps it; all strips it whatever the host says.
            loaded = loadOptions.StripSpace switch
            {
                XPathSpaceStripping.All => DocumentWhitespace.StripAll(loaded),
                XPathSpaceStripping.None => loaded,
                _ => Filter is { } filter ? filter(loaded) : loaded,
            };
        }

        if (loaded is not null && loadOptions.XsdValidation != XPathSchemaValidation.Skip)
        {
            loaded = Validate(loaded, resolver, loadOptions, validator!, cancellationToken);
            invalid = loaded is null;
            if (invalid)
            {
                _ = _invalid.Add(key);
            }
        }

        _documents[key] = loaded;
        return loaded;
    }

    private XmlDocumentTree? Validate(
        XmlDocumentTree document,
        IXPathResourceResolver resolver,
        XPathDocumentLoadOptions loadOptions,
        IXPathDocumentValidator validator,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Schema location hints are external resources: the same rule as for the targets of XInclude.
        IResourceResolver? hints =
            !loadOptions.UseXsiSchemaLocation ? null
            : loadOptions.TrustExternal
                ? new DocumentInclusion.CountingResolver(resolver, loadOptions, TryReserveRequest)
            : DenyAllResourceResolver.Instance;
        var validated = validator.Validate(document, loadOptions, hints, cancellationToken);
        if (validated is null)
        {
            return null;
        }

        ValidatedTreeAnnotationSource.Register(validated);
        return validated.Document;
    }

    /// <summary>Gets the text of an absolute URI under an encoding, loading and decoding it through the resolver on first use.</summary>
    /// <param name="resolver">The resolver of the context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="baseUri">The base URI that the reference was resolved against, <see langword="null"/> for none.</param>
    /// <param name="absolute">The absolute URI.</param>
    /// <param name="encoding">The name of the encoding, <see langword="null"/> to infer it.</param>
    /// <param name="fallback"><see langword="true"/> to replace what cannot be decoded and what is no XML character with U+FFFD (XPath 4.0).</param>
    /// <param name="text">The text when the result is <see langword="true"/>.</param>
    /// <param name="error">The error code of the text functions when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the resource is retrieved and decodes into XML characters.</returns>
    /// <exception cref="ArgumentNullException">An argument that is not optional is <see langword="null"/>.</exception>
    internal bool TryGetText(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute,
        string? encoding,
        bool fallback,
        out string text,
        out XPathErrorCode error
    )
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(absolute);

        // The names of the encodings match without regard to case, so the spelling is not part of the key (#1869).
        var key = encoding is null ? absolute : $"{absolute}\0{encoding.ToUpperInvariant()}";
        if (fallback)
        {
            key += "\0fallback";
        }

        if (!_texts.TryGetValue(key, out var entry))
        {
            // The bytes are pooled per absolute URI: one request however the encoding is spelled, and one resource for every decoding.
            if (!_contents.TryGetValue(absolute, out var content))
            {
                content = TryReserveRequest() ? LoadContent(resolver, reference, baseUri, absolute) : null;
                _contents[absolute] = content;
            }

            entry = content is { } bytes
                ? TextDecoding.TryDecode(bytes, encoding, fallback, out var decoded, out var decodeError)
                    ? (decoded, default)
                    : (null, decodeError)
                : (null, DocumentErrors.FOUT1170);
            _texts[key] = entry;
        }

        text = entry.Text ?? string.Empty;
        error = entry.Error;
        return entry.Text is not null;
    }

    private static ReadOnlyMemory<byte>? LoadContent(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute
    )
    {
        var request = new ResourceRequest(ResourceKind.XPathText, reference, baseUri, absolute);
        using var result = resolver.Resolve(in request, CancellationToken.None);
        if (
            result.Status != ResourceStatus.Found
            || !ResourceContent.TryRead(in result, ValidationLimits.Default.MaxResourceSize, out var content)
        )
        {
            return null;
        }

        // A copy, because the pooled bytes outlive the result.
        return content.ToArray();
    }

    private static XmlDocumentTree? Load(
        IXPathResourceResolver resolver,
        string reference,
        string? baseUri,
        string absolute,
        XmlReaderOptions options,
        XPathDocumentLoadOptions loadOptions,
        int limit,
        Func<bool> reserveRequest
    )
    {
        var request = new ResourceRequest(ResourceKind.XPathDocument, reference, baseUri, absolute);
        using var result = resolver is IXPathOptionsAwareResourceResolver aware
            ? aware.Resolve(in request, loadOptions, CancellationToken.None)
            : resolver.Resolve(in request, CancellationToken.None);
        if (
            result.Status != ResourceStatus.Found
            || !ResourceContent.TryRead(in result, ValidationLimits.Default.MaxResourceSize, out var content)
        )
        {
            return null;
        }

        var documentUri = UriReference.AbsoluteOrNull(result.SystemId ?? absolute);
        try
        {
            // A validating load reads the internal subset only: no external subset or entity is requested (trust-external widens nothing here).
            var readerOptions = loadOptions.DtdValidation
                ? options.WithDtdProcessing(true).WithExternalAccess(null)
                : options;
            var tree = XmlDocumentLoader.LoadFromMemoryWithSystemId(
                content,
                XmlDocumentLoader.WithSystemId(readerOptions, documentUri),
                documentUri
            );
            if (loadOptions.DtdValidation && !IsValid(content.Span, readerOptions, documentUri))
            {
                return null;
            }

            // xinclude: the targets go through the resolver, and only under trust-external (it never overrides a refusal).
            return loadOptions.XInclude
                ? DocumentInclusion.Expand(tree, documentUri, resolver, loadOptions, limit, reserveRequest)
                : tree;
        }
        catch (XmlParseException)
        {
            return null;
        }
    }

    // fn:doc: a validating parse needs a DOCTYPE declaration, and the content has to be valid against it. The validator denies external
    // access, so a document with an external subset is not valid here instead of being checked against a subset that was skipped.
    private static bool IsValid(ReadOnlySpan<byte> content, XmlReaderOptions options, string? systemId) =>
        DoctypeProbe.HasDoctype(content, options) && DtdValidatorInstance.Validate(content, systemId).IsValid;

    private static readonly IDtdValidator DtdValidatorInstance = SchemaValidator.ForDtd().Build();
}
