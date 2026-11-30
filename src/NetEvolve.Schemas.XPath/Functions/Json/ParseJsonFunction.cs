namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// <c>fn:parse-json($json-text as xs:string?[, $options as map(*)]) as item()?</c> (Functions and Operators 3.1, 17.4.1): the JSON text
/// as an XDM value (<see cref="JsonParser"/>). The empty sequence gives the empty sequence. It exists from XPath 3.1 on.
/// </summary>
/// <remarks>
/// Errors: FOJS0001 for a syntax error, FOJS0003 for a repeated key under <c>duplicates=reject</c>, FOJS0005 for an option value that is
/// not allowed, XPTY0004 for an option of the wrong type. See <see cref="JsonParser"/> for the limitations.
/// </remarks>
internal sealed class ParseJsonFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="ParseJsonFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    public ParseJsonFunction(bool withOptions)
        : base(
            "parse-json",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ? [new(XPathItemType.String, Occurrence.ZeroOrOne), new(XPathItemType.Item, Occurrence.ExactlyOne)]
                : [new(XPathItemType.String, Occurrence.ZeroOrOne)]
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The text or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = JsonOptions.Read(invocation.Arguments);
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            _ = argument[0].TryGetString(out var text);
            invocation.Result = JsonParser.Parse(text!, in options, invocation.Context);
        }

        return XPathEvaluationStatus.Ok;
    }
}
