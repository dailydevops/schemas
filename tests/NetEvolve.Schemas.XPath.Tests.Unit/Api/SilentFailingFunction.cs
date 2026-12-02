namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A host function that reports an error and sets no diagnostic.</summary>
internal sealed class SilentFailingFunction(XPathQName name) : XPathHostFunction(name, 0, 0)
{
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => XPathEvaluationStatus.Error;
}
