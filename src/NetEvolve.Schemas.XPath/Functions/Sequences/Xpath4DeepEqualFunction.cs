namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:deep-equal</c> of XPath 4.0 (Functions and Operators 4.0): <c>deep-equal($input1 as item()*, $input2 as item()*,
/// $options as (xs:string | map(*))? := {})</c>. The comparison is <see cref="Xpath4DeepEquality"/>.
/// </summary>
internal sealed class Xpath4DeepEqualFunction : SequenceFunction, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="Xpath4DeepEqualFunction"/> class.</summary>
    public Xpath4DeepEqualFunction()
        : base("deep-equal", 2, 3, [Items, Items, Items]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">An option has the wrong type (XPTY0004) or value (FOJS0005), the collation is not registered (FOCH0002), or the nesting is too deep.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments.Length > 2 ? invocation.Arguments[2] : XdmSequence.Empty;
        var options = DeepEqualOptions.Read(in argument, invocation.Context, invocation.Collations);
        var equality = new Xpath4DeepEquality(invocation.Context, options);

        var first = invocation.Arguments[0];
        var second = invocation.Arguments[1];
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(equality.TopLevel(in first, in second)));
        return XPathEvaluationStatus.Ok;
    }
}
