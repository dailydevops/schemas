namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using NetEvolve.Schemas.XPath.Api;

/// <summary>The body of a higher-order function: it reads the converted arguments and sets the result.</summary>
/// <param name="invocation">The call.</param>
/// <returns>The status.</returns>
internal delegate XPathEvaluationStatus HigherOrderBody(ref XPathFunctionCall invocation);
