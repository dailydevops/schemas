namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;

/// <summary><c>fn:max</c>: the greatest value of the argument (<see cref="ExtremumFunction"/>).</summary>
internal sealed class MaxFunction : ExtremumFunction
{
    /// <summary>Initializes a new instance of the <see cref="MaxFunction"/> class.</summary>
    /// <param name="binaryOrdering">Whether <c>xs:hexBinary</c> and <c>xs:base64Binary</c> values are ordered (XPath 3.1); the function then serves XPath 3.1 only, otherwise XPath 2.0 and 3.0.</param>
    public MaxFunction(bool binaryOrdering = false)
        : base("max", ComparisonRelation.GreaterThan, binaryOrdering) { }
}
