namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:replicate</c> (Functions and Operators 4.0, 2.1.10): the input repeated <c>$count</c> times; a negative count is a type error (XPTY0004).</summary>
internal sealed class ReplicateFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="ReplicateFunction"/> class.</summary>
    public ReplicateFunction()
        : base("replicate", 2, 2, [Items, new XPathParameterType(XPathItemType.Integer, Occurrence.ExactlyOne)]) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The count is negative (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        _ = invocation.Arguments[1][0].TryGetInteger(out var count);
        if (count < 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (input.Count == 0 || count == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        // The budget is charged for every item produced, so a huge count fails before it allocates.
        var total = checked(input.Count * count);
        invocation.Context.Charge(total);
        var result = new XdmItem[total];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = input[i % input.Count];
        }

        invocation.Result = XdmSequence.FromOwnedArray(result);
        return XPathEvaluationStatus.Ok;
    }
}
