namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:foot</c> (Functions and Operators 4.0, 2.1.3): the last item of the sequence, the empty sequence for the empty sequence.</summary>
internal sealed class FootFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="FootFunction"/> class.</summary>
    public FootFunction()
        : base("foot", 1, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            invocation.Result = XdmSequence.Create(argument[argument.Count - 1]);
        }

        return XPathEvaluationStatus.Ok;
    }
}
