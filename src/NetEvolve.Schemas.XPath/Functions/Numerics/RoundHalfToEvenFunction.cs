namespace NetEvolve.Schemas.XPath.Functions.Numerics;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:round-half-to-even</c> (Functions and Operators 1.0, 6.4.5): the argument rounded to a precision, a tie to the even neighbor,
/// in the type of the argument: 2.5 gives 2 and 3.5 gives 4. The precision is the number of fraction digits kept and defaults to 0; a
/// negative precision rounds to a power of ten, so 12350 with a precision of -2 gives 12400. The empty sequence gives the empty sequence.
/// </summary>
/// <remarks>A precision of an <c>xs:integer</c> beyond 64 bits is saturated to the 64-bit range: a positive one keeps every digit and a negative one clears every digit (#719).</remarks>
internal sealed class RoundHalfToEvenFunction : NumericFunction
{
    /// <summary>Initializes a new instance of the <see cref="RoundHalfToEvenFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose precision may be the empty sequence, which stands for zero.</param>
    public RoundHalfToEvenFunction(bool xpath4 = false)
        : base(
            "round-half-to-even",
            1,
            2,
            [OptionalNumeric, xpath4 ? new(XPathItemType.Integer, Occurrence.ZeroOrOne) : OneInteger]
        ) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            invocation.Result = argument;
            return XPathEvaluationStatus.Ok;
        }

        // The function conversion has matched the precision against xs:integer exactly once; one beyond 64 bits is saturated.
        var precision =
            invocation.Arguments.Length > 1 && !invocation.Arguments[1].IsEmpty
                ? invocation.Arguments[1][0].GetSaturatedInteger()
                : 0;

        invocation.Result = XdmSequence.Create(NumericRounding.RoundHalfToEven(argument[0], precision));
        return XPathEvaluationStatus.Ok;
    }
}
