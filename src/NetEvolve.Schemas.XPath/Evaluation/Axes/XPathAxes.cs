namespace NetEvolve.Schemas.XPath.Evaluation.Axes;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Per-axis facts of the eighteen axes.</summary>
internal static class XPathAxes
{
    private const XPathAxisProperties Forward = XPathAxisProperties.InDocumentOrder | XPathAxisProperties.DuplicateFree;
    private const XPathAxisProperties Backward = XPathAxisProperties.Reverse | XPathAxisProperties.DuplicateFree;

    /// <summary>Gets the delivery properties of an axis for one context node: the input for deciding whether a step needs sorting and duplicate removal.</summary>
    /// <param name="axis">The axis.</param>
    /// <returns>The properties.</returns>
    public static XPathAxisProperties GetProperties(Axis axis) =>
        axis switch
        {
            Axis.Ancestor
            or Axis.AncestorOrSelf
            or Axis.Preceding
            or Axis.PrecedingSibling
            or Axis.PrecedingOrSelf
            or Axis.PrecedingSiblingOrSelf => Backward,
            _ => Forward,
        };
}
