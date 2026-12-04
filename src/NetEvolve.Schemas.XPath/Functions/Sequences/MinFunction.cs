namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;

/// <summary><c>fn:min</c>: the least value of the argument (<see cref="ExtremumFunction"/>).</summary>
internal sealed class MinFunction : ExtremumFunction
{
    /// <summary>Initializes a new instance of the <see cref="MinFunction"/> class.</summary>
    /// <param name="binaryOrdering">Whether <c>xs:hexBinary</c> and <c>xs:base64Binary</c> values are ordered (XPath 3.1); the function then serves XPath 3.1 only, otherwise XPath 2.0 and 3.0.</param>
    public MinFunction(bool binaryOrdering = false)
        : base("min", ComparisonRelation.LessThan, binaryOrdering) { }
}
