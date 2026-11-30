namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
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
/// of <c>duplicates</c> is <c>retain</c>. Limitations: a number is written as the canonical form of its <c>xs:double</c> value; a
/// character that XML cannot hold becomes U+FFFD, and the fallback function is not used for it; see <see cref="JsonParser"/>.
/// </remarks>
internal sealed class JsonToXmlFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="JsonToXmlFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    public JsonToXmlFunction(bool withOptions)
        : base(
            "json-to-xml",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ? [new(XPathItemType.String, Occurrence.ZeroOrOne), new(XPathItemType.Item, Occurrence.ExactlyOne)]
                : [new(XPathItemType.String, Occurrence.ZeroOrOne)]
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The text or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = JsonOptions.Read(invocation.Arguments, toXml: true);
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            _ = argument[0].TryGetString(out var text);
            var xml = JsonParser.ParseToXml(text!, in options, invocation.Context);
            XmlDocumentTree tree;
            try
            {
                tree = XmlDocumentLoader.LoadFromMemory(xml.AsMemory(), XmlReaderOptions.Default);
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
