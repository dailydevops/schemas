namespace NetEvolve.Schemas.XPath.Functions.Json;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// <c>fn:json-doc($href as xs:string?[, $options as map(*)]) as item()?</c> (Functions and Operators 3.1, 17.4.2): the text of the resource
/// that the reference names, loaded through the resolver of the evaluation context like <c>fn:unparsed-text</c>, parsed like
/// <c>fn:parse-json</c>. The empty sequence gives the empty sequence. It exists from XPath 3.1 on.
/// </summary>
/// <remarks>
/// Errors: FOUT1170, FOUT1190, and FOUT1200 when the resource cannot be read as text (<see cref="DocumentErrors"/>; the default resolver
/// denies every URI), and the errors of <see cref="ParseJsonFunction"/>. Limitation: the encoding is inferred (UTF-8 unless a byte order
/// mark says otherwise); the function holds the static base URI like <c>fn:doc</c> (<see cref="DocumentFunction"/>).
/// </remarks>
internal sealed class JsonDocFunction : DocumentFunction
{
    /// <summary>Initializes a new instance of the <see cref="JsonDocFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public JsonDocFunction(bool withOptions, StaticBase staticBaseUri = default)
        : base(
            "json-doc",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ? [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne)]
                : [OptionalString],
            staticBaseUri,
            null
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The resource cannot be read as text, or the text or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = JsonOptions.Read(invocation.Arguments);
        if (invocation.Arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var reference = Text(invocation.Arguments[0]);
        if (
            ResourceUris.Resolve(reference, StaticBaseUri, out var absolute) != ResourceUriStatus.Resolved
            || invocation.Context.ResourceResolver is not { } resolver
        )
        {
            throw DocumentErrors.Exception(DocumentErrors.FOUT1170);
        }

        if (
            !DocumentPool
                .For(invocation.Context)
                .TryGetText(resolver, reference, StaticBaseUri, absolute!, null, false, out var text, out var error)
        )
        {
            throw DocumentErrors.Exception(error);
        }

        invocation.Result = JsonParser.Parse(text, in options, invocation.Context);
        return XPathEvaluationStatus.Ok;
    }
}
