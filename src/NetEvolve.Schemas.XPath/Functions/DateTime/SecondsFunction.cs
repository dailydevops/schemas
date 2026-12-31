namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:seconds($value as xs:decimal?) as xs:dayTimeDuration?</c>: the <c>xs:dayTimeDuration</c> whose length in seconds is the value. The
/// empty sequence gives the empty sequence.
/// </summary>
/// <remarks>
/// A numeric argument is converted to <c>xs:decimal</c> as the coercion rules of XPath 4.0 do, so an <c>xs:double</c> or <c>xs:float</c> is
/// accepted: NaN and the infinities are FOCA0002, and a length beyond the range of a duration is FODT0002.
/// </remarks>
internal sealed class SecondsFunction : Xpath4DateTimeFunction
{
    /// <summary>Initializes a new instance of the <see cref="SecondsFunction"/> class.</summary>
    public SecondsFunction()
        : base("seconds", 1, 1, [OptionalAtomic]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            var seconds = TemporalRange.CheckSeconds(ToDecimal(argument[0]), XPathErrorCodes.FODT0002);
            invocation.Result = XdmSequence.Create(
                XdmItem.FromDuration(new XsdDuration(0, seconds), DurationKind.DayTime)
            );
        }

        return XPathEvaluationStatus.Ok;
    }

    private static XsdDecimal ToDecimal(in XdmItem item)
    {
        if (item.TryGetInteger(out var integer))
        {
            return new XsdDecimal(integer, 0);
        }

        if (item.TryGetDecimal(out var number))
        {
            return number;
        }

        if (item.TryGetDouble(out var wide))
        {
            return FromDouble(wide);
        }

        if (item.TryGetFloat(out var narrow))
        {
            return FromDouble(narrow);
        }

        if (item.TryGetUntypedAtomic(out var lexical))
        {
            _ = UntypedAtomicCast.Cast(lexical!, XdmTypeId.XsDecimal, false, false).TryGetDecimal(out var parsed);
            return parsed;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static XsdDecimal FromDouble(double value)
    {
        var converted = DecimalArithmetic.FromDouble(value);
        return converted.Success ? converted.Value : throw XPathErrors.Exception(XPathErrorCodes.FOCA0002);
    }
}
