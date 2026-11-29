namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// <c>current-merge-key()</c> (XSLT 3.0 section 15.6.2): the merge key of the group that <c>xsl:merge</c> is processing, one atomic value
/// per merge key. Outside a merge action, and in a function body, the function raises XTDE3510.
/// </summary>
internal sealed class CurrentMergeKeyFunction : XPathHostFunction
{
    internal CurrentMergeKeyFunction()
        : base(XsltFunctionScope.Name("current-merge-key"), 0, 0) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Context.Host.HostState is XsltFunctionHost { Caller.Merge: { } state })
        {
            invocation.Result = state.Key;
            return XPathEvaluationStatus.Ok;
        }

        invocation.Diagnostic = new XPathDiagnostic(
            new XPathErrorCode("XTDE3510"),
            XPathErrorKind.Dynamic,
            "The current merge key is absent: current-merge-key() is used outside xsl:merge-action.",
            -1,
            0
        );
        return XPathEvaluationStatus.Error;
    }
}
