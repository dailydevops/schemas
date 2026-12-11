namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:trunk</c> (Functions and Operators 4.0, 2.1.15): every item of the sequence but the last; the empty sequence for a sequence of fewer than two items.</summary>
internal sealed class TrunkFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="TrunkFunction"/> class.</summary>
    public TrunkFunction()
        : base("trunk", 1, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.Count > 1)
        {
            var rest = new XdmItem[argument.Count - 1];
            for (var i = 0; i < rest.Length; i++)
            {
                rest[i] = argument[i];
            }

            invocation.Result = XdmSequence.FromOwnedArray(rest);
        }

        return XPathEvaluationStatus.Ok;
    }
}
