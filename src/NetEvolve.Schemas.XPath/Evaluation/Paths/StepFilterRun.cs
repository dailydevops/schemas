namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The state of one run of an axis step with a <see cref="StepNodeFilter"/>.</summary>
internal abstract class StepFilterRun
{
    /// <summary>Determines whether a node that the axis delivered passes the node test.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="candidate">The node.</param>
    /// <returns><see langword="true"/> when the node passes.</returns>
    public abstract bool Matches(XPathEvaluationContext context, in XdmItem candidate);
}
