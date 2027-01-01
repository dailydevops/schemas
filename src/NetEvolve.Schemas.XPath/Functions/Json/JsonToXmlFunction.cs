namespace NetEvolve.Schemas.XPath.Functions.Json;

using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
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
/// under XPath 3.1 and for a host without a schema-assembling validator (<see cref="XPathHostSlots.DocumentValidator"/>), FOJS0005 for an option value that is not allowed, XPTY0004 for an option of the wrong type. The default
/// of <c>duplicates</c> is <c>retain</c>, and <c>reject</c> under <c>validate=true</c>, which excludes <c>retain</c> (FOJS0005). A number keeps its lexical form, and a leading byte order mark is ignored. The result has the
/// static base URI as its base URI, like the one of <c>fn:parse-xml</c>; the function registry binds it. Limitations: a
/// Under XPath 4.0 the option <c>validate</c> validates the result against the schema of <see cref="JsonXmlSchema"/> with the validator of the host,
/// which annotates the element and attribute nodes (<c>j:arrayType</c>, <c>j:numberType</c>, and so on) and types the value of a number as <c>xs:double</c>.
/// The schema is embedded and assembled without a resolver, so the call reads nothing from outside; the imported schema of the host is not used for it.
/// A result that the schema rejects (a number out of the range of <c>xs:double</c>, for example <c>1e400</c>) is FOJS0001, because the text has no valid
/// representation. Limitation: with <c>liberal=true</c> the draft allows an implementation-defined schema; the same schema applies.
/// Limitations: a
/// character that XML 1.0 cannot hold goes to the fallback function (U+FFFD by default) under XPath 3.1; under XPath 4.0 a C0 control character that
/// the parser permits is kept in the result tree, which is then read as XML 1.1; see <see cref="JsonParser"/>.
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

    // The schema of a validator is assembled once: the assembled schema is thread-safe and holds no state of a call.
    private static readonly ConditionalWeakTable<IXPathSchemaAssemblingValidator, IXPathAssembledSchema> Assembled =
        new();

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
            var xml = JsonParser.ParseToXml(text!, in options, invocation.Context, out var needsXml11);
            XmlDocumentTree tree;
            try
            {
                // A C0 control character that XPath 4.0 permits is a restricted character of XML 1.1: the text is then read as XML 1.1.
                tree = needsXml11
                    ? XmlDocumentLoader.LoadFromMemoryWithBaseUri(
                        ("<?xml version=\"1.1\"?>" + xml).AsMemory(),
                        XmlReaderOptions.Default.WithXml11Processing(true),
                        _baseUri
                    )
                    : XmlDocumentLoader.LoadFromMemoryWithBaseUri(xml.AsMemory(), XmlReaderOptions.Default, _baseUri);
            }
            catch (XmlParseException)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0001);
            }

            invocation.Result = XdmSequence.Create(
                XdmItem.FromNode(options.Validate ? Validate(invocation.Context, tree) : new XPathNode(tree.Document))
            );
        }

        return XPathEvaluationStatus.Ok;
    }

    // The result is validated by the validator of the host against the embedded schema; a validator that cannot assemble a schema is as good as none.
    private static XPathNode Validate(XPathEvaluationContext context, XmlDocumentTree tree)
    {
        if (context.Host.DocumentValidator is not IXPathSchemaAssemblingValidator validator)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOJS0004);
        }

        var schema = Assembled.GetValue(validator, static key =>
            key.Assemble(
                new XPathXsdValidatorOptions
                {
                    UseImportedSchema = false,
                    Schemas = [new XPathXsdSchemaDocument(JsonXmlSchema.Text, null)],
                },
                resolver: null,
                CancellationToken.None
            ) ?? throw XPathErrors.Exception(XPathErrorCodes.FOJS0004)
        );

        var outcome = schema.Validate(tree.Document, context.CancellationToken);
        if (!outcome.IsValid || outcome.Typed is not { } validated)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOJS0001);
        }

        ValidatedTreeAnnotationSource.Register(validated);
        return new XPathNode(outcome.TypedRoot);
    }
}
