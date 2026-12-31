namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:json-to-xml($json-text as xs:string?[, $options as map(*)]) as document-node()?</c> (Functions and Operators 3.1, 17.1.1): the
/// JSON text as a document node in the XML representation of JSON. The empty sequence gives the empty sequence. It exists from XPath 3.1 on.
/// </summary>
/// <remarks>
/// Errors: FOJS0001 for a syntax error, FOJS0003 for a repeated key under <c>duplicates=reject</c>, FOJS0004 for <c>validate=true</c>
/// (no schema-aware processing), FOJS0005 for an option value that is not allowed, XPTY0004 for an option of the wrong type. The default
/// of <c>duplicates</c> is <c>retain</c>. A number keeps its lexical form, and a leading byte order mark is ignored. The result has the
/// static base URI as its base URI, like the one of <c>fn:parse-xml</c>; the function registry binds it. Limitations: a
/// character that XML 1.0 cannot hold goes to the fallback function (U+FFFD by default) under XPath 3.1; under XPath 4.0 a C0 control character that
/// the parser permits becomes U+FFFD in the result tree; see <see cref="JsonParser"/>.
/// </remarks>
internal sealed class JsonToXmlFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="JsonToXmlFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    /// <param name="v40"><see langword="true"/> for the XPath 4.0 form: the permitted characters, and an empty option argument.</param>
    /// <param name="staticBaseUri">The static base URI that the result gets as its base URI, <see langword="null"/> for none.</param>
    public JsonToXmlFunction(bool withOptions, bool v40 = false, StaticBase staticBaseUri = default)
        : base(
            "json-to-xml",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ?
                [
                    new(XPathItemType.String, Occurrence.ZeroOrOne),
                    new(XPathItemType.Item, v40 ? Occurrence.ZeroOrOne : Occurrence.ExactlyOne),
                ]
                : [new(XPathItemType.String, Occurrence.ZeroOrOne)]
        )
    {
        _withOptions = withOptions;
        _v40 = v40;
        _baseUri = staticBaseUri.Text;
    }

    private readonly bool _withOptions;
    private readonly bool _v40;
    private readonly string? _baseUri;

    /// <summary>Gets a value indicating whether this is the two-argument form.</summary>
    internal bool TakesOptions => _withOptions;

    /// <summary>Gets a value indicating whether this is the XPath 4.0 form.</summary>
    internal bool IsVersion40 => _v40;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _v40 ? XPathVersionMask.V40 : XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The text or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = JsonOptions.Read(invocation.Arguments, toXml: true, v40: _v40);
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            _ = argument[0].TryGetString(out var text);
            var xml = JsonParser.ParseToXml(text!, in options, invocation.Context);
            XmlDocumentTree tree;
            try
            {
                tree = XmlDocumentLoader.LoadFromMemoryWithBaseUri(xml.AsMemory(), XmlReaderOptions.Default, _baseUri);
            }
            catch (XmlParseException)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0001);
            }

            invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree.Document)));
        }

        return XPathEvaluationStatus.Ok;
    }
}
