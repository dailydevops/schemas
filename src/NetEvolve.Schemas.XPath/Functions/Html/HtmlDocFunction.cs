namespace NetEvolve.Schemas.XPath.Functions.Html;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:html-doc($source as xs:string?, $options as map(*)? := {}) as document-node(*:html)?</c> (Functions and Operators 4.0): the octets of the
/// resource, loaded like <c>fn:unparsed-binary</c>, parsed like <c>fn:parse-html</c>.
/// </summary>
/// <remarks>
/// Errors: FOUT1170 when the resource cannot be retrieved (the reference is no absolute or resolvable URI reference, the context has no resolver,
/// the resolver denies or does not know the resource, or it exceeds the size limit), and the errors of <see cref="ParseHtmlFunction"/>. The
/// resolver of the context decides about access, as for the other resource functions, and the default one denies every URI; nothing that the
/// content names is ever fetched.
/// </remarks>
internal sealed class HtmlDocFunction : DocumentFunction
{
    public HtmlDocFunction(StaticBase staticBaseUri = default)
        : base(
            "html-doc",
            1,
            2,
            [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)],
            staticBaseUri,
            null
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The resource cannot be retrieved or parsed, or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = HtmlOptions.Read(ref invocation);
        if (invocation.Arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var reference = Text(invocation.Arguments[0]);
        if (
            ResourceUris.Resolve(reference, StaticBaseUri, out var absolute) != ResourceUriStatus.Resolved
            || invocation.Context.ResourceResolver is not { } resolver
            || !DocumentPool
                .For(invocation.Context)
                .TryGetBytes(resolver, reference, StaticBaseUri, absolute!, out var content)
        )
        {
            throw DocumentErrors.Exception(DocumentErrors.FOUT1170);
        }

        var tree = HtmlParser.Parse(
            content.Span,
            options.Encoding,
            options.FailOnError,
            invocation.Context.Limits,
            invocation.Context.CancellationToken
        );
        invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree.Document)));
        return XPathEvaluationStatus.Ok;
    }
}
