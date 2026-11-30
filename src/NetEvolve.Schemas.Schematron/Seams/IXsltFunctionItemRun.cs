namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// What a run offers besides evaluating: calling a function item that an expression of kind <see cref="QueryExpressionKind.FunctionItem"/>
/// evaluated to (<c>on-duplicates</c> of <c>xsl:map</c>, XSLT 3.0 section 22.1.1).
/// </summary>
/// <remarks>
/// The run of the XPath binding implements this interface too (an <see cref="IQueryRun"/> has no member for it), as for
/// <see cref="IXsltRegexRun"/>. The seam is general: a later use of function items (#1626) evaluates with
/// <see cref="IQueryRun.TryEvaluate"/> and calls here.
/// </remarks>
internal interface IXsltFunctionItemRun : IQueryRun
{
    /// <summary>Calls a function item.</summary>
    /// <param name="source">The expression the item came from; it locates a failure.</param>
    /// <param name="function">The function item.</param>
    /// <param name="focus">The focus of the call.</param>
    /// <param name="arguments">The arguments; their number must be the arity of the function.</param>
    /// <param name="result">The result when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns>The status; <see cref="QueryStatus.Problem"/> for an error of the call (wrong arity, an error of the function).</returns>
    QueryStatus TryCallFunction(
        QueryExpression source,
        in XdmItem function,
        in QueryFocus focus,
        ReadOnlySpan<XdmSequence> arguments,
        out XdmSequence result
    );
}
