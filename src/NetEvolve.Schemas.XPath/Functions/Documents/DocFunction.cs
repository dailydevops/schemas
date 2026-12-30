namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:doc($uri as xs:string?[, $options as map(*)?]) as document-node()?</c> (Functions and Operators 1.0, 15.5.4): the document that the reference names,
/// loaded through the resolver of the evaluation context and pooled, so the same absolute URI gives the identical node. The empty
/// sequence gives the empty sequence.
/// </summary>
/// <remarks>
/// <para>
/// Errors: FODC0005 for a reference that is no URI reference or has a fragment identifier; FODC0002 when the resource cannot be
/// retrieved: the context has no resolver, the resolver denies or does not know the resource, the reference is relative and the
/// function holds no absolute static base URI, the resource exceeds the size limit, it is not well formed, or the options of the load
/// cannot be met (an <c>xi:include</c> target needs <c>trust-external</c>). The default resolver denies every URI, so nothing is accessed.
/// The two-argument form (XPath 4.0 only) reads the option map into <see cref="XPathDocumentLoadOptions"/>
/// (<see cref="DocumentLoadOptionReader"/>): XPTY0004 for an invalid key or value, FODC0008 for an <c>xsd-validation</c> value that is no
/// mode (or a <c>type</c> that the schema does not define), FODC0009 for a mode that the host cannot validate (no
/// <see cref="XPathHostSlots.DocumentValidator"/>, or a <c>type</c> mode for a validator that cannot assess a type), and FODC0014 when the
/// document is not valid.
/// </para>
/// <para>
/// Limitations: the document is loaded with the reader options the function holds, which are the secure defaults for the one in the
/// default catalog, so under XPath 3.1 and lower a document type declaration needs an explicit option (<see cref="DocumentFunction"/>).
/// A failed load is pooled, so the error is stable. Fragment identifiers are refused and not resolved against the document.
/// </para>
/// <para>
/// XPath 4.0 (the forms with <c>version40</c>, and the two-argument form): a document type declaration is read, and everything external goes
/// through <see cref="Functions.Delta3.ExternalAccessGate"/>: the external subset and the entities need <c>trust-external</c> and
/// <see cref="Context.XPathEvaluationContext.AllowExternalEntities"/>, and a document that needs one without them is FODC0016, while
/// <c>xinclude</c> needs <c>trust-external</c> alone. <c>dtd-validation</c> gives FODC0007 for a document without a DTD and for an invalid one.
/// </para>
/// </remarks>
internal sealed class DocFunction : DocumentFunction
{
    private readonly bool _withOptions;
    private readonly bool _version40;

    /// <summary>Initializes a new instance of the <see cref="DocFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocFunction(StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(false, false, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="DocFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocFunction(bool withOptions, StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(withOptions, withOptions, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="DocFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="version40"><see langword="true"/> for the form of XPath 4.0, which reads the document type declaration and gates every external resource; the two-argument form is one.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocFunction(
        bool withOptions,
        bool version40,
        StaticBase staticBaseUri = default,
        XmlReaderOptions? options = null
    )
        : base(
            "doc",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ? [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]
                : [OptionalString],
            staticBaseUri,
            options
        )
    {
        _withOptions = withOptions;
        _version40 = version40 || withOptions;
    }

    /// <summary>Gets a value indicating whether this is the two-argument form with the option map.</summary>
    internal bool TakesOptions => _withOptions;

    /// <summary>Gets a value indicating whether this is a form of XPath 4.0.</summary>
    internal bool IsVersion40 => _version40;

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _version40 ? XPathVersionMask.V40 : XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The reference is no URI (FODC0005), the resource cannot be retrieved (FODC0002), or an option is invalid (XPTY0004, FODC0008) or unsupported (FODC0009), or the document is not valid (FODC0014).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            if (_withOptions && !invocation.Arguments[1].IsEmpty && !XdmMap.TryRead(invocation.Arguments[1], out _))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            return XPathEvaluationStatus.Ok;
        }

        var loadOptions = XPathDocumentLoadOptions.Default;
        if (_withOptions && !invocation.Arguments[1].IsEmpty)
        {
            if (!XdmMap.TryRead(invocation.Arguments[1], out var map))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            loadOptions = DocumentLoadOptionReader.Read(map!, false, out _);
        }

        var status = TryLoad(invocation.Context, Text(argument), loadOptions, _version40, out var tree);
        if (status != DocumentStatus.Loaded)
        {
            throw XPathErrors.Exception(
                status switch
                {
                    DocumentStatus.InvalidUri => XPathErrorCodes.FODC0005,
                    DocumentStatus.Invalid => XPathErrorCodes.FODC0014,
                    DocumentStatus.DtdInvalid => XPathErrorCodes.FODC0007,
                    DocumentStatus.NotTrusted => XPathErrorCodes.FODC0016,
                    _ => XPathErrorCodes.FODC0002,
                }
            );
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree!.Document)));
        return XPathEvaluationStatus.Ok;
    }
}
