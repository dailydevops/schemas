namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A host function that declares parameter types and returns its first argument as it received it.</summary>
internal sealed class TypedHostFunction(XPathQName name, int minArity, int maxArity, params string[] parameterTypes)
    : XPathHostFunction(name, minArity, maxArity)
{
    public override IReadOnlyList<string> ParameterTypes => parameterTypes;

    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = invocation.Arguments[0];
        return XPathEvaluationStatus.Ok;
    }
}
