namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:duration-to-seconds($value as xs:dayTimeDuration?) as xs:decimal?</c>: the length of the duration in seconds, with the fraction and
/// the sign: the inverse of <c>fn:seconds</c>, and not the seconds component that <c>fn:seconds-from-duration</c> gives.
/// </summary>
/// <remarks>
/// The argument type is <c>xs:duration</c> and the months are checked, because the coercion rules of XPath 4.0 accept an
/// <c>xs:duration</c> or <c>xs:yearMonthDuration</c> value that has no months and reject one that has some (XPTY0004).
/// </remarks>
internal sealed class DurationToSecondsFunction : Xpath4DateTimeFunction
{
    /// <summary>Initializes a new instance of the <see cref="DurationToSecondsFunction"/> class.</summary>
    public DurationToSecondsFunction()
        : base("duration-to-seconds", 1, 1, [new XPathParameterType(XPathItemType.Duration, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            XsdDecimal seconds;
            if (argument[0].IsBeyondCap)
            {
                _ = argument[0].TryGetBigDuration(out var big);
                seconds = big.Months != 0 ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004) : big.Seconds;
            }
            else
            {
                _ = argument[0].TryGetDuration(out var value);
                seconds = value.Months != 0 ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004) : value.Seconds;
            }

            invocation.Result = XdmSequence.Create(XdmItem.FromDecimal(seconds));
        }

        return XPathEvaluationStatus.Ok;
    }
}
