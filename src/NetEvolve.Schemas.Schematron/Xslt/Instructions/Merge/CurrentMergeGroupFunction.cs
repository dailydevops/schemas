namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>current-merge-group()</c> and <c>current-merge-group($source-name)</c> (XSLT 3.0 section 15.6.1): the items of the merge group that
/// <c>xsl:merge</c> is processing, from every merge source or from the one with the given name. The state is read from the function
/// caller that the run puts into the host state slot. Outside a merge action, in a function body, the function raises XTDE3480; a name
/// that no merge source has raises XTDE3490.
/// </summary>
internal sealed class CurrentMergeGroupFunction : XPathFunction
{
    internal CurrentMergeGroupFunction()
        : base(
            XsltFunctionScope.Name("current-merge-group"),
            0,
            1,
            [new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne)]
        ) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Context.Host.HostState is not XsltFunctionHost { Caller.Merge: { } state })
        {
            return Fail(
                ref invocation,
                "XTDE3480",
                "The current merge group is absent: current-merge-group() is used outside xsl:merge-action."
            );
        }

        if (invocation.Arguments.Length == 0)
        {
            invocation.Result = state.Group;
            return XPathEvaluationStatus.Ok;
        }

        _ = invocation.Arguments[0][0].TryGetString(out var name);
        if (state.TryGetSource(name!, out var group))
        {
            invocation.Result = group;
            return XPathEvaluationStatus.Ok;
        }

        return Fail(ref invocation, "XTDE3490", $"No xsl:merge-source has the name '{name}'.");
    }

    private static XPathEvaluationStatus Fail(ref XPathFunctionCall invocation, string code, string message)
    {
        invocation.Diagnostic = new XPathDiagnostic(new XPathErrorCode(code), XPathErrorKind.Dynamic, message, -1, 0);
        return XPathEvaluationStatus.Error;
    }
}
