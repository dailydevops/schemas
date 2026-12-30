namespace NetEvolve.Schemas.XPath.Functions.Numerics;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:is-NaN($value as xs:anyAtomicType) as xs:boolean</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15): <see langword="true"/> for the
/// <c>xs:float</c> or <c>xs:double</c> value NaN, <see langword="false"/> for every other atomic value, an <c>xs:untypedAtomic</c> value and the string <c>"NaN"</c> included,
/// because nothing is cast. The argument is atomized by the function conversion rules, so an array gives its members, and the empty sequence, a
/// sequence of more than one item, a map, and a function item are errors there (XPTY0004 and FOTY0013). The function exists in XPath 4.0 only.
/// </summary>
internal sealed class IsNaNFunction : NumericFunction
{
    private static readonly XPathParameterType OneAtomic = new(XPathItemType.AnyAtomic, Occurrence.ExactlyOne);

    /// <summary>Initializes a new instance of the <see cref="IsNaNFunction"/> class.</summary>
    public IsNaNFunction()
        : base("is-NaN", 1, 1, [OneAtomic]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var item = invocation.Arguments[0][0];
        var isNaN =
            (item.TryGetDouble(out var floating) && double.IsNaN(floating))
            || (item.TryGetFloat(out var single) && float.IsNaN(single));
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(isNaN));
        return XPathEvaluationStatus.Ok;
    }
}
