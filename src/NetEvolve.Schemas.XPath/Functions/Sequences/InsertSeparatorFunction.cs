namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:insert-separator</c> (Functions and Operators 4.0, 2.1.7): the separator between each pair of adjacent items of the input.
/// The input is returned unchanged for an empty separator or fewer than two items.
/// </summary>
internal sealed class InsertSeparatorFunction : Xpath4SequenceFunction
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Initializes a new instance of the <see cref="InsertSeparatorFunction"/> class.</summary>
    public InsertSeparatorFunction()
        : base("insert-separator", 2, 2, [Items, Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var separator = invocation.Arguments[1];
        if (input.Count < 2 || separator.IsEmpty)
        {
            invocation.Result = input;
            return XPathEvaluationStatus.Ok;
        }

        // The result holds the input and a separator between each pair, so the budget is charged for all of it before it is built.
        var total = input.Count + ((long)(input.Count - 1) * separator.Count);
        invocation.Context.Charge(total);
        var result = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, NoLocation);
        try
        {
            for (var i = 0; i < input.Count; i++)
            {
                if (i > 0)
                {
                    for (var j = 0; j < separator.Count; j++)
                    {
                        result.Add(separator[j]);
                    }
                }

                result.Add(input[i]);
            }

            invocation.Result = result.ToSequence();
        }
        finally
        {
            result.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
