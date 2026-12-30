namespace NetEvolve.Schemas.XPath.Functions.Numerics;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:round($value as xs:numeric?, $precision as xs:integer? := 0, $mode as enum(...)? := 'half-to-ceiling') as xs:numeric?</c> (Functions and
/// Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15): the value rounded to a multiple of ten to the power of minus the precision by one of the nine rounding
/// modes. An empty precision is 0 and an empty mode is <c>'half-to-ceiling'</c>, which is the rounding of XPath 3.1. A mode that is not one of the nine names is a type error
/// (XPTY0004), as the coercion to the enumeration type gives. The function is a V40 overload that comes before the XPath 3.0 and 3.1 form
/// (<see cref="RoundWithPrecisionFunction"/>), which stays as it is.
/// </summary>
/// <remarks>The mode is declared as <c>xs:string?</c> and checked against the nine names when the function runs: the function conversion has no enumeration type.</remarks>
internal sealed class RoundWithModeFunction : NumericFunction
{
    private static readonly XPathParameterType OptionalInteger = new(XPathItemType.Integer, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType OptionalString = new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <summary>Initializes a new instance of the <see cref="RoundWithModeFunction"/> class.</summary>
    public RoundWithModeFunction()
        : base("round", 2, 3, [OptionalNumeric, OptionalInteger, OptionalString]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var mode = NumericRoundingMode.HalfToCeiling;
        if (arguments.Length > 2 && !arguments[2].IsEmpty)
        {
            _ = arguments[2][0].TryGetString(out var name);
            if (!NumericRoundingModes.TryParse(name ?? string.Empty, out mode))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        // The mode is checked before the value, so that a bad mode is an error for the empty sequence as well.
        var value = arguments[0];
        if (value.IsEmpty)
        {
            invocation.Result = value;
            return XPathEvaluationStatus.Ok;
        }

        var precision = arguments[1].IsEmpty ? 0L : arguments[1][0].GetSaturatedInteger();
        invocation.Result = XdmSequence.Create(NumericRounding.Round(value[0], precision, mode));
        return XPathEvaluationStatus.Ok;
    }
}
