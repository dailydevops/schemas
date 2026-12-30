namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:doc-available($uri as xs:string?[, $options as map(*)?]) as xs:boolean</c> (Functions and Operators 1.0, 15.5.5): whether <c>fn:doc</c> with the same
/// arguments returns a document node, which it does for a resource that loads and is pooled for the later <c>fn:doc</c>. The empty
/// sequence gives <see langword="false"/>, and so does every condition for which <c>fn:doc</c> raises FODC0002 or FODC0005.
/// </summary>
/// <remarks>
/// <para>
/// A reference that is no URI reference or has a fragment identifier gives <see langword="false"/> and raises no error: the QT3 case
/// K2-SeqDocAvailableFunc-1a expects it, and the cases of the specification erratum FO.E26 accept it.
/// </para>
/// <para>
/// The two-argument form (XPath 4.0 only) reads the option map like <c>fn:doc</c> does (<see cref="DocumentLoadOptionReader"/>): XPTY0004 for an invalid
/// key or value, FODC0008 for an <c>xsd-validation</c> value that is no mode. Every other reason that <c>fn:doc</c> has to raise an error is <see langword="false"/> here: a
/// document that is not valid against its DTD (FODC0007) or its schema (FODC0014), one that needs an external resource that is not trusted (FODC0016), and a
/// validation that the host cannot do (FODC0009, a processor limitation).
/// </para>
/// </remarks>
internal sealed class DocAvailableFunction : DocumentFunction
{
    private readonly bool _withOptions;
    private readonly bool _version40;

    /// <summary>Initializes a new instance of the <see cref="DocAvailableFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocAvailableFunction(StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(false, false, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="DocAvailableFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocAvailableFunction(bool withOptions, StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : this(withOptions, withOptions, staticBaseUri, options) { }

    /// <summary>Initializes a new instance of the <see cref="DocAvailableFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="version40"><see langword="true"/> for the form of XPath 4.0, which reads the document type declaration and gates every external resource; the two-argument form is one.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocAvailableFunction(
        bool withOptions,
        bool version40,
        StaticBase staticBaseUri = default,
        XmlReaderOptions? options = null
    )
        : base(
            "doc-available",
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
    /// <exception cref="XPathException">An option is invalid (XPTY0004, FODC0008), or <c>xsd-validation</c> names a type that the schema does not define (FODC0008).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var loadOptions = XPathDocumentLoadOptions.Default;
        if (_withOptions && !invocation.Arguments[1].IsEmpty)
        {
            if (!XdmMap.TryRead(invocation.Arguments[1], out var map))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            loadOptions = DocumentLoadOptionReader.Read(map!, false, out _);
        }

        var argument = invocation.Arguments[0];
        var status = DocumentStatus.Unavailable;
        if (!argument.IsEmpty)
        {
            try
            {
                status = TryLoad(invocation.Context, Text(argument), loadOptions, _version40, out _);
            }
            catch (XPathException failure) when (failure.Diagnostic.Code == XPathErrorCodes.FODC0009.LocalName)
            {
                // The host cannot validate: a processor limitation, which the function reports as unavailable (not as an error).
            }
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(status == DocumentStatus.Loaded));
        return XPathEvaluationStatus.Ok;
    }
}
