namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;

/// <summary><c>fn:identity</c> (Functions and Operators 4.0, 2.1.5): its argument; a node is returned as the identical node, not as a copy.</summary>
internal sealed class IdentityFunction : Xpath4SequenceFunction
{
    /// <summary>Initializes a new instance of the <see cref="IdentityFunction"/> class.</summary>
    public IdentityFunction()
        : base("identity", 1, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = invocation.Arguments[0];
        return XPathEvaluationStatus.Ok;
    }
}
