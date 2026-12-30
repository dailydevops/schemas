namespace NetEvolve.Schemas.XPath.Functions.Csv;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// <c>fn:parse-csv($value as xs:string?, $options as map(*)? := {}) as fn:parsed-csv-structure-record?</c> (Functions and Operators 4.0).
/// </summary>
/// <remarks>Errors: FOCV0001 for a quoting error, FOCV0002 for an invalid delimiter option, XPTY0004 for an unknown option or one of the wrong type; the <see langword="get"/> entry raises FOCV0004 for an unknown column name.</remarks>
internal sealed class ParseCsvFunction : Delta4Function
{
    public ParseCsvFunction()
        : base("parse-csv", 1, 2, [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)])
    { }

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The input or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = CsvOptions.Read(ref invocation);
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            _ = argument[0].TryGetString(out var text);
            invocation.Result = CsvRecord.Create(CsvTable.Parse(text!, options, invocation.Context));
        }

        return XPathEvaluationStatus.Ok;
    }
}
