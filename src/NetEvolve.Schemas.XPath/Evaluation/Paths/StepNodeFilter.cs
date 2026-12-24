namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// A node test of an axis step that the fast name and kind matcher cannot express: an XPath 4.0 union node test or dynamic node test. The filter
/// is part of the compiled expression and holds no evaluation state; <see cref="Begin"/> makes the state of one run of the step.
/// </summary>
internal abstract class StepNodeFilter
{
    /// <summary>Prepares one run of the step, which can cover several origin nodes.</summary>
    /// <param name="context">The evaluation context, with the focus of the step.</param>
    /// <returns>The run; the caller disposes of nothing.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">A dynamic node test raises an error.</exception>
    public abstract StepFilterRun Begin(XPathEvaluationContext context);
}
