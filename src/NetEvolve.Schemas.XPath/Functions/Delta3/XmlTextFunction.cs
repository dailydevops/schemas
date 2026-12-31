namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of <c>fn:parse-xml</c> and <c>fn:parse-xml-fragment</c> (Functions and Operators 3.1, 14.9): the string is parsed with the
/// reader options of the function, which are the secure defaults of the XML package with the document type declaration processed
/// (the internal subset only, no external access, and the expansion limits of the package), so internal entities are expanded and
/// attribute defaults apply, as 14.9 allows. A
/// string that does not parse is FODC0006; the empty sequence gives the empty sequence.
/// </summary>
/// <remarks>
/// <para>
/// Limitation: a call reaches the evaluation context only, which carries no static context, so the function holds the static base URI
/// itself, like <see cref="Documents.DocFunction"/>; the registry binds the one of the static context when it resolves the call
/// (#806), and the one in the default catalog holds none, so its nodes have no base URI.
/// </para>
/// <para>
/// The forms of XPath 4.0 (qt4cg/qtspecs <c>f0c99407</c>) differ from the forms of 3.1, which stay as they were. They take an
/// <c>xs:hexBinary</c> or <c>xs:base64Binary</c> value as well as a string, they read the option map, and they are secure by default:
/// the external subset, the external parameter entities, and the external general entities are read only when the option
/// <c>trust-external</c> is <see langword="true"/> and the host has set <see cref="XPathEvaluationContext.AllowExternalEntities"/> as well, so an
/// expression never widens the policy of the host. A document that needs one of them otherwise is FODC0016, and the resolver is not
/// asked. <c>xinclude</c> needs <c>trust-external</c> alone; the resolver decides about every target.
/// </para>
/// <para>
/// Under <c>dtd-validation</c> the whitespace that the DTD marks as ignorable is removed, whatever <c>strip-space</c> says.
/// Limitations: <c>retain-location</c> is accepted and ignored, because the tree keeps no location. With <c>dtd-validation</c> the
/// content is parsed up to three times (the load, the DTD validator, and the reader of the declarations), each of which requests the
/// external subset; every request counts against the limit of external resources.
/// </para>
/// </remarks>
internal abstract class XmlTextFunction : Delta3Function
{
    private readonly string? _baseUri;
    private readonly XmlReaderOptions _options;
    private readonly bool _withOptions;
    private readonly bool _version40;

    /// <summary>Initializes a new instance of the <see cref="XmlTextFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="version40"><see langword="true"/> for the form of XPath 4.0, which takes binary input and is secure by default; the two-argument form is one.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none; a relative URI counts as none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="localName"/> is empty.</exception>
    protected XmlTextFunction(
        string localName,
        bool withOptions,
        bool version40,
        StaticBase staticBaseUri,
        XmlReaderOptions? options
    )
        : base(
            localName,
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            ParameterTypes(withOptions, version40 || withOptions)
        )
    {
        _withOptions = withOptions;
        _version40 = version40 || withOptions;
        _baseUri = staticBaseUri.Text;
        _options = options ?? XmlReaderOptions.Default.WithDtdProcessing(true);
    }

    /// <summary>Gets a value indicating whether this is the two-argument form with the option map.</summary>
    internal bool TakesOptions => _withOptions;

    /// <summary>Gets a value indicating whether this is a form of XPath 4.0.</summary>
    internal bool IsVersion40 => _version40;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _version40 ? XPathVersionMask.V40 : base.Versions;

    /// <summary>Gets the static base URI that the function holds, <see langword="null"/> for none.</summary>
    protected string? BaseUri => _baseUri;

    /// <summary>Gets the reader options.</summary>
    protected XmlReaderOptions Options => _options;

    /// <summary>Gets the function whose option map is read.</summary>
    protected abstract DocumentOptionsOf OptionsOf { get; }

    /// <summary>Gets a value indicating whether the function may read external resources (the external subset, entities, and includes) when they are trusted.</summary>
    protected abstract bool ReadsExternalResources { get; }

    /// <inheritdoc />
    /// <exception cref="XPathException">The string is not well formed (FODC0006), an option is invalid (XPTY0004, FODC0008) or unsupported (FODC0009), the document is not valid against its DTD (FODC0007) or its schema (FODC0014), or it needs an external resource that is not trusted (FODC0016).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        var loadOptions = XPathDocumentLoadOptions.Default;
        string? optionBase = null;
        if (_withOptions && !invocation.Arguments[1].IsEmpty)
        {
            if (!XdmMap.TryRead(invocation.Arguments[1], out var map))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            loadOptions = DocumentLoadOptionReader.Read(map!, OptionsOf, out optionBase);
        }

        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        RequireSupported(invocation.Context, loadOptions);
        var tree = _version40
            ? ParseVersion40(invocation.Context, argument[0], loadOptions, optionBase ?? BaseUri)
            : ParseVersion31(invocation.Context, argument[0]);

        if (loadOptions.StripSpace == XPathSpaceStripping.All)
        {
            tree = DocumentWhitespace.StripAll(tree);
        }

        if (loadOptions.XsdValidation != XPathSchemaValidation.Skip)
        {
            tree = Validate(invocation.Context, tree, loadOptions);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree.Document)));
        return XPathEvaluationStatus.Ok;
    }

    // Asking for XSD validation without a validator in the context is FODC0009. A named type needs a validator that can assess a type (FODC0009
    // otherwise, so the load is never treated as a plain strict one), and a type that the schema does not define is FODC0008, as for fn:doc.
    private static void RequireSupported(XPathEvaluationContext context, XPathDocumentLoadOptions loadOptions)
    {
        var validator = context.Host.DocumentValidator;
        if (loadOptions.XsdValidation != XPathSchemaValidation.Skip && validator is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
        }

        if (loadOptions.XsdType is not { } type)
        {
            return;
        }

        if (validator is not IXPathTypedDocumentValidator typed)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
        }

        if (!typed.HasType(type.NamespaceName, type.LocalName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0008);
        }
    }

    // The validator of the host assesses the parsed tree like a loaded document; schema location hints are external resources, so they are
    // never fetched: a hint that is needed makes the document invalid (FODC0014).
    private static XmlDocumentTree Validate(
        XPathEvaluationContext context,
        XmlDocumentTree tree,
        XPathDocumentLoadOptions loadOptions
    )
    {
        var validated = context.Host.DocumentValidator!.Validate(
            tree,
            loadOptions,
            loadOptions.UseXsiSchemaLocation ? DenyAllResourceResolver.Instance : null,
            context.CancellationToken
        ) ?? throw XPathErrors.Exception(XPathErrorCodes.FODC0014);
        ValidatedTreeAnnotationSource.Register(validated);
        return validated.Document;
    }

    /// <summary>Parses the string into a tree whose first node is a document node.</summary>
    /// <param name="text">The string.</param>
    /// <param name="options">The reader options of this call.</param>
    /// <param name="baseUri">The base URI of the tree, <see langword="null"/> for none.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The string is not well formed or breaks a limit.</exception>
    protected abstract XmlDocumentTree Parse(string text, XmlReaderOptions options, string? baseUri);

    /// <summary>Parses the octets into a tree whose first node is a document node; the encoding is detected.</summary>
    /// <param name="content">The octets.</param>
    /// <param name="options">The reader options of this call.</param>
    /// <param name="baseUri">The base URI of the tree, <see langword="null"/> for none.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The octets are not a well-formed document or break a limit.</exception>
    protected abstract XmlDocumentTree ParseBinary(
        ReadOnlyMemory<byte> content,
        XmlReaderOptions options,
        string? baseUri
    );

    // XPath 3.1: a string only; external general entities are read when the context opts in and has a resolver, the resolver decides about each URI.
    private XmlDocumentTree ParseVersion31(XPathEvaluationContext context, in XdmItem item)
    {
        _ = item.TryGetString(out var text);
        try
        {
            return Parse(text!, ExternalEntityOptions(context), BaseUri);
        }
        catch (XmlParseException)
        {
            throw Delta3Errors.InvalidXml();
        }
    }

    private XmlDocumentTree ParseVersion40(
        XPathEvaluationContext context,
        in XdmItem item,
        XPathDocumentLoadOptions loadOptions,
        string? baseUri
    )
    {
        ReadOnlyMemory<byte> octets = default;
        string? text = null;
        var binary = item.TryGetBinary(out var value);
        if (binary)
        {
            octets = value.ToArray();
        }
        else if (
            item.TryGetString(out text)
            || item.TypeId == XdmTypeId.UntypedAtomic
            || item.TypeId == XdmTypeId.AnyUri
        )
        {
            text ??= StringFunction.OfAtomic(in item);

            // A string is decoded already: a byte order mark at its start has no meaning and is ignored (14.9).
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }
        }
        else
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (!ReadsExternalResources)
        {
            return ParseWithoutExternalAccess(octets, text, binary, baseUri);
        }

        var pool = DocumentPool.For(context);
        var resolver = context.ResourceResolver;

        // The external subset and the entities: the option of the expression and the switch of the host.
        var entities = new ExternalAccessGate(
            resolver,
            loadOptions,
            loadOptions.TrustExternal && context.AllowExternalEntities,
            pool.TryReserveRequest
        );
        var readerOptions = _options.WithExternalAccess(ExternalAccessGate.Access(entities));
        XmlDocumentTree tree;
        try
        {
            tree = binary ? ParseBinary(octets, readerOptions, baseUri) : Parse(text!, readerOptions, baseUri);
        }
        catch (XmlParseException)
        {
            throw entities.Refused ? Refusal() : Delta3Errors.InvalidXml();
        }

        // A parser may carry on without an external resource that was refused; the result would then lack content.
        if (entities.Refused)
        {
            throw Refusal();
        }

        if (loadOptions.DtdValidation)
        {
            ValidateAgainstDtd(context, entities, octets, text, binary, baseUri);

            // Whitespace that the DTD marks as ignorable goes, whatever strip-space says (all strips it later anyway).
            if (loadOptions.StripSpace != XPathSpaceStripping.All)
            {
                tree = StripIgnorable(entities, readerOptions, tree, octets, text, binary, baseUri);
            }
        }

        return loadOptions.XInclude ? Include(context, pool, resolver, tree, loadOptions, baseUri) : tree;
    }

    private XmlDocumentTree ParseWithoutExternalAccess(
        ReadOnlyMemory<byte> octets,
        string? text,
        bool binary,
        string? baseUri
    )
    {
        try
        {
            return binary ? ParseBinary(octets, _options, baseUri) : Parse(text!, _options, baseUri);
        }
        catch (XmlParseException)
        {
            throw Delta3Errors.InvalidXml();
        }
    }

    // dtd-validation: the document needs a document type declaration, and the content has to be valid against it. The validator reads
    // the external subset through the same gate as the parser, so it never reaches a resource that the parser could not.
    private void ValidateAgainstDtd(
        XPathEvaluationContext context,
        ExternalAccessGate gate,
        ReadOnlyMemory<byte> octets,
        string? text,
        bool binary,
        string? baseUri
    )
    {
        // The probe reads through an empty resolver: it needs the declaration only, and must not fetch anything.
        var probeOptions = _options.WithExternalAccess(ExternalAccessGate.Access(EmptyResourceResolver.Instance));
        var hasDoctype = binary
            ? DoctypeProbe.HasDoctype(octets.Span, probeOptions)
            : DoctypeProbe.HasDoctype(text.AsMemory(), probeOptions);
        if (!hasDoctype)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0007);
        }

        var validator = ExternalAccessGate.CreateValidator(gate);
        var systemId = UriReference.AbsoluteOrNull(baseUri);
        var result = binary
            ? validator.Validate(octets.Span, systemId, context.CancellationToken)
            : validator.Validate(text.AsSpan(), systemId, context.CancellationToken);
        if (gate.Refused)
        {
            throw Refusal();
        }

        if (!result.IsValid)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0007);
        }
    }

    // The declarations are read through the same gate as the parser and the validator, so this counts one more request.
    private static XmlDocumentTree StripIgnorable(
        ExternalAccessGate gate,
        XmlReaderOptions readerOptions,
        XmlDocumentTree tree,
        ReadOnlyMemory<byte> octets,
        string? text,
        bool binary,
        string? baseUri
    )
    {
        var options = XmlDocumentLoader.WithSystemId(readerOptions, UriReference.AbsoluteOrNull(baseUri));
        var declarations = binary
            ? DoctypeProbe.ReadDeclarations(octets.Span, options)
            : DoctypeProbe.ReadDeclarations(text.AsMemory(), options);
        if (gate.Refused)
        {
            throw Refusal();
        }

        // Without the declarations (the limit is reached) the ignorable whitespace cannot be told.
        return gate.LimitReached || declarations is null
            ? throw XPathErrors.Exception(XPathErrorCodes.FODC0002)
            : DocumentWhitespace.StripIgnorable(tree, declarations);
    }

    // xinclude: the targets go through the resolver under trust-external alone; a failed include is an error of the retrieval.
    private static XmlDocumentTree Include(
        XPathEvaluationContext context,
        DocumentPool pool,
        IXPathResourceResolver? resolver,
        XmlDocumentTree tree,
        XPathDocumentLoadOptions loadOptions,
        string? baseUri
    )
    {
        var gate = new ExternalAccessGate(resolver, loadOptions, loadOptions.TrustExternal, pool.TryReserveRequest);

        // The gate counts the requests; the trust it enforces itself, so the engine is always given the gate.
        return DocumentInclusion.Expand(
            tree,
            UriReference.AbsoluteOrNull(baseUri),
            gate,
            loadOptions.WithTrustExternal(true),
            context.MaxExternalResources,
            static () => true
        ) ?? throw (gate.Refused ? Refusal() : XPathErrors.Exception(XPathErrorCodes.FODC0002));
    }

    private static XPathException Refusal() => XPathErrors.Exception(XPathErrorCodes.FODC0016);

    // XPath 3.1: external general entities are read only when the context opts in and has a resolver; the resolver decides about each URI.
    private XmlReaderOptions ExternalEntityOptions(XPathEvaluationContext context) =>
        context is { AllowExternalEntities: true, ResourceResolver: { } resolver }
            ? _options.WithExternalAccess(
                DtdValidationOptions
                    .Default.WithResolver(new GeneralEntityOnlyResolver(resolver))
                    .WithAllowExternalSubset(true)
                    .WithAllowExternalParameterEntities(true)
                    .WithAllowExternalGeneralEntities(true)
            )
            : _options;

    private static XPathParameterType[] ParameterTypes(bool withOptions, bool version40)
    {
        // XPath 4.0: (xs:string | xs:hexBinary | xs:base64Binary)?; the body checks the type, so an untyped value and a node are read as a string.
        var value = version40 ? new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne) : OptionalString;
        return withOptions ? [value, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)] : [value];
    }
}
