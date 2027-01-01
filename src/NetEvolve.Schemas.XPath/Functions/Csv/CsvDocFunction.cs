namespace NetEvolve.Schemas.XPath.Functions.Csv;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// <c>fn:csv-doc($source as xs:string?, $options as map(*)? := {}) as fn:parsed-csv-structure-record?</c> (Functions and Operators 4.0):
/// the text of the resource, loaded like <c>fn:unparsed-text</c>, parsed like <c>fn:parse-csv</c>.
/// </summary>
/// <remarks>Errors: FOUT1170, FOUT1190, and FOUT1200 when the resource cannot be read as text, and the errors of <see cref="ParseCsvFunction"/>.</remarks>
internal sealed class CsvDocFunction : DocumentFunction
{
    public CsvDocFunction(StaticBase staticBaseUri = default)
        : base(
            "csv-doc",
            1,
            2,
            [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)],
            staticBaseUri,
            null
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The resource cannot be read as text, or the text or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = CsvOptions.Read(ref invocation);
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
                .TryGetText(
                    resolver,
                    reference,
                    StaticBaseUri,
                    absolute!,
                    null,
                    false,
                    out var text,
                    out var error,
                    v40: true
                )
        )
        {
            throw DocumentErrors.Exception(error);
        }

        invocation.Result = CsvRecord.Create(CsvTable.Parse(text, options, invocation.Context));
        return XPathEvaluationStatus.Ok;
    }
}
