namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of the document functions <c>fn:doc</c>, <c>fn:doc-available</c>, and <c>fn:collection</c>, and of the text functions: every
/// one is a built-in function of the <c>fn</c> namespace that holds the static base URI itself, like <see cref="Functions.QNames.StaticBaseUriFunction"/>,
/// and reads the argument as <c>xs:string?</c>.
/// </summary>
/// <remarks>
/// Limitation: a call reaches the evaluation context only, which carries no static context, so the function holds the static base URI and
/// the reader options; the ones in the default catalog hold none and use the secure reader defaults, so a relative reference is
/// unresolvable and a document type declaration is refused. A host that wants either registers a function built over them (the layering
/// of the function registry lets it override the one in the catalog). Wiring the static context to a call is #752 and, for the base URI,
/// #806; binding these functions to the schema base URI is SCH-63.
/// </remarks>
internal abstract class DocumentFunction : NodeFunction
{
    private readonly string? _staticBaseUri;
    private readonly XmlReaderOptions _options;

    /// <summary>Initializes a new instance of the <see cref="DocumentFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none; a relative URI counts as none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="localName"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arity range is invalid, or the number of parameter types lies outside it.</exception>
    protected DocumentFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters,
        StaticBase staticBaseUri,
        XmlReaderOptions? options
    )
        : base(localName, minArity, maxArity, parameters)
    {
        _staticBaseUri = staticBaseUri.Text;
        _options = options ?? XmlReaderOptions.Default;
    }

    /// <summary>Gets <c>xs:string?</c>: the argument is atomized, an <c>xs:untypedAtomic</c> is cast, and an <c>xs:anyURI</c> is promoted.</summary>
    protected static XPathParameterType OptionalString => new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <summary>Gets the static base URI that the function holds.</summary>
    protected string? StaticBaseUri => _staticBaseUri;

    /// <summary>Reads an argument that the function conversion has matched against <c>xs:string?</c>.</summary>
    /// <param name="argument">The argument: empty or one string.</param>
    /// <returns>The string; the zero-length string for the empty sequence.</returns>
    protected static string Text(in XdmSequence argument)
    {
        if (argument.IsEmpty)
        {
            return string.Empty;
        }

        _ = argument[0].TryGetString(out var text);
        return text!;
    }

    /// <summary>Gets the document of a reference from the pool of the context, loading it through the resolver of the context on first use.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="tree">The document when the result is <see cref="DocumentStatus.Loaded"/>.</param>
    /// <returns>The status.</returns>
    protected DocumentStatus TryLoad(XPathEvaluationContext context, string reference, out XmlDocumentTree? tree) =>
        TryLoad(context, reference, XPathDocumentLoadOptions.Default, out tree);

    /// <summary>Gets the document of a reference under the options of the load, from the pool of the context, loading it through the resolver of the context on first use.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="loadOptions">The options of the load; <see cref="XPathDocumentLoadOptions.Default"/> loads exactly what the overload without options loads.</param>
    /// <param name="tree">The document when the result is <see cref="DocumentStatus.Loaded"/>.</param>
    /// <returns>The status.</returns>
    protected DocumentStatus TryLoad(
        XPathEvaluationContext context,
        string reference,
        XPathDocumentLoadOptions loadOptions,
        out XmlDocumentTree? tree
    ) => Load(context, reference, _staticBaseUri, _options, loadOptions, default, out tree);

    /// <summary>Gets the document of a reference under the options of the load and a policy for external access, from the pool of the context.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="loadOptions">The options of the load.</param>
    /// <param name="version40"><see langword="true"/> for the load of XPath 4.0 (<see cref="DocumentLoadPolicy"/>).</param>
    /// <param name="tree">The document when the result is <see cref="DocumentStatus.Loaded"/>.</param>
    /// <returns>The status.</returns>
    protected DocumentStatus TryLoad(
        XPathEvaluationContext context,
        string reference,
        XPathDocumentLoadOptions loadOptions,
        bool version40,
        out XmlDocumentTree? tree
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        return Load(
            context,
            reference,
            _staticBaseUri,
            _options,
            loadOptions,
            new DocumentLoadPolicy(version40, version40 && context.AllowExternalEntities),
            out tree
        );
    }

    /// <summary>Gets the document of a reference under the options of the load; the one loader that <c>fn:doc</c> and <c>document()</c> share.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="staticBaseUri">The base URI that a relative reference resolves against, <see langword="null"/> for none.</param>
    /// <param name="readerOptions">The reader options; <see cref="XmlReaderOptions.Default"/> are the secure defaults.</param>
    /// <param name="loadOptions">The options of the load.</param>
    /// <param name="tree">The document when the result is <see cref="DocumentStatus.Loaded"/>.</param>
    /// <returns>The status.</returns>
    /// <exception cref="XPathException">The options ask for validation and the context holds no validator (FODC0009).</exception>
    internal static DocumentStatus Load(
        XPathEvaluationContext context,
        string reference,
        string? staticBaseUri,
        XmlReaderOptions readerOptions,
        XPathDocumentLoadOptions loadOptions,
        out XmlDocumentTree? tree
    ) => Load(context, reference, staticBaseUri, readerOptions, loadOptions, default, out tree);

    /// <summary>Gets the document of a reference under the options of the load and a policy for external access.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference as written.</param>
    /// <param name="staticBaseUri">The base URI that a relative reference resolves against, <see langword="null"/> for none.</param>
    /// <param name="readerOptions">The reader options; <see cref="XmlReaderOptions.Default"/> are the secure defaults.</param>
    /// <param name="loadOptions">The options of the load.</param>
    /// <param name="policy">The policy of the load; the default one is the load of XPath 3.1 and lower, which <c>document()</c> uses.</param>
    /// <param name="tree">The document when the result is <see cref="DocumentStatus.Loaded"/>.</param>
    /// <returns>The status.</returns>
    /// <exception cref="XPathException">The options ask for validation and the context holds no validator (FODC0009).</exception>
    internal static DocumentStatus Load(
        XPathEvaluationContext context,
        string reference,
        string? staticBaseUri,
        XmlReaderOptions readerOptions,
        XPathDocumentLoadOptions loadOptions,
        DocumentLoadPolicy policy,
        out XmlDocumentTree? tree
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(readerOptions);
        ArgumentNullException.ThrowIfNull(loadOptions);

        tree = null;
        var validator = context.Host.DocumentValidator;
        if (loadOptions.XsdValidation != XPathSchemaValidation.Skip && validator is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
        }

        if (loadOptions.XsdType is { } type)
        {
            // A validator that cannot assess a type never gets the load as a plain strict one.
            if (validator is not IXPathTypedDocumentValidator typed)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
            }

            if (!typed.HasType(type.NamespaceName, type.LocalName))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FODC0008);
            }
        }

        var status = ResourceUris.Resolve(reference, staticBaseUri, out var absolute);
        if (status == ResourceUriStatus.Invalid)
        {
            return DocumentStatus.InvalidUri;
        }

        if (status == ResourceUriStatus.NoBase || context.ResourceResolver is not { } resolver)
        {
            return DocumentStatus.Unavailable;
        }

        tree = DocumentPool
            .For(context)
            .GetDocument(
                resolver,
                reference,
                staticBaseUri,
                absolute!,
                readerOptions,
                loadOptions,
                validator,
                policy,
                context.CancellationToken,
                out var failure
            );
        return tree is not null ? DocumentStatus.Loaded : failure;
    }

    /// <summary>Looks up a collection: the argument, or the default collection of the context for the empty one.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="argument">The argument matched against <c>xs:string?</c>; <see langword="default"/> and the empty sequence mean the default collection.</param>
    /// <returns>The absolute URIs of the members in order.</returns>
    /// <exception cref="XPathException">The argument is no URI (FODC0004) or the collection is not available (FODC0002).</exception>
    protected IReadOnlyList<string> CollectionMembers(XPathEvaluationContext context, in XdmSequence argument)
    {
        ArgumentNullException.ThrowIfNull(context);

        var reference = (argument.IsEmpty ? context.DefaultCollection : Text(argument))
            ?? throw XPathErrors.Exception(XPathErrorCodes.FODC0002);

        var status = ResourceUris.Resolve(reference, _staticBaseUri, out var absolute);
        if (status == ResourceUriStatus.Invalid)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0004);
        }

        if (status == ResourceUriStatus.NoBase)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0002);
        }

        if (context.AvailableCollections.TryGetValue(absolute!, out var declared))
        {
            return declared;
        }

        if (
            context.ResourceResolver is not ICollectionResourceResolver resolver
            || !DocumentPool.For(context).TryReserveRequest()
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0002);
        }

        var request = new ResourceRequest(ResourceKind.XPathDocument, reference, _staticBaseUri, absolute);
        return resolver.ResolveCollection(in request, CancellationToken.None)
            ?? throw XPathErrors.Exception(XPathErrorCodes.FODC0002);
    }
}
