namespace NetEvolve.Schemas.XPath.Evaluation.Temporal;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The operators of <see cref="TemporalArithmetic"/> on the unbounded types (#2434): used when an operand is beyond the cap, and, for a
/// static context that opted in, when the capped operator overflows. A result within the cap gets the capped representation again.
/// </summary>
/// <remarks>Limitation: the digit cap of <see cref="XsdDecimal"/> still applies to seconds, products, and quotients (FODT0002).</remarks>
internal static class BigTemporalArithmetic
{
    // 400 years of the Gregorian calendar are 146097 days.
    private static readonly XsdDecimal CycleSeconds = new(146097L * 86400L, 0);

    /// <summary>Applies a table entry, and repeats it on the unbounded types when it ends at a temporal cap.</summary>
    public static XdmItem Retry(
        ContextBinaryOperatorImplementation implementation,
        ArithmeticOperator @operator,
        in XdmItem left,
        in XdmItem right,
        XPathEvaluationContext context
    )
    {
        try
        {
            return implementation(left, right, context);
        }
        catch (XPathException exception) when (exception.Diagnostic.QName.LocalName is "FODT0001" or "FODT0002")
        {
            return Apply(@operator, in left, in right, context.ImplicitTimezoneMinutes, YearNumbering.Xsd11);
        }
    }

    /// <summary>Applies an operator to operands of types that have an entry for it.</summary>
    /// <remarks><paramref name="xsd11"/> says whether the years are numbered by XML Schema 1.1, which XPath 4.0 follows.</remarks>
    public static XdmItem Apply(
        ArithmeticOperator @operator,
        in XdmItem left,
        in XdmItem right,
        int implicitTimezoneMinutes,
        bool xsd11
    )
    {
        try
        {
            var subtract = @operator == ArithmeticOperator.Subtract;
            if (IsMoment(in left))
            {
                return IsMoment(in right)
                    ? Difference(in left, in right, implicitTimezoneMinutes, xsd11)
                    : Move(in left, in right, subtract, xsd11);
            }

            if (IsMoment(in right))
            {
                return Move(in right, in left, false, xsd11);
            }

            if (!left.TryGetBigDuration(out var a))
            {
                return Scale(in right, in left, false);
            }

            if (!right.TryGetBigDuration(out var b))
            {
                return Scale(in left, in right, @operator == ArithmeticOperator.Divide);
            }

            var yearMonth = left.Kind == XdmItemKind.YearMonthDuration;
            if (@operator == ArithmeticOperator.Divide)
            {
                var divisor = yearMonth ? new XsdDecimal(b.Months, 0) : b.Seconds;
                if (divisor.Sign == 0)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOAR0001);
                }

                var quotient = DecimalArithmetic.Divide(yearMonth ? new XsdDecimal(a.Months, 0) : a.Seconds, divisor);
                return quotient.Success
                    ? XdmItem.FromDecimal(quotient.Value)
                    : throw XPathErrors.Exception(XPathErrorCodes.FOAR0002);
            }

            return yearMonth
                ? YearMonth(subtract ? a.Months - b.Months : a.Months + b.Months)
                : DayTime(subtract ? a.Seconds.Subtract(b.Seconds) : a.Seconds.Add(b.Seconds));
        }
        catch (OverflowException)
        {
            throw XPathErrors.Exception(
                IsMoment(in left) || IsMoment(in right) ? XPathErrorCodes.FODT0001 : XPathErrorCodes.FODT0002
            );
        }
    }

    private static bool IsMoment(in XdmItem item) =>
        item.Kind is XdmItemKind.DateTime or XdmItemKind.Date or XdmItemKind.Time;

    private static XdmItem Difference(in XdmItem left, in XdmItem right, int timezone, bool xsd11)
    {
        _ = left.TryGetBigTemporal(out var a);
        _ = right.TryGetBigTemporal(out var b);
        return DayTime(
            TemporalValues.Instant(in a, timezone, xsd11).Subtract(TemporalValues.Instant(in b, timezone, xsd11))
        );
    }

    // As TemporalValues.AddDuration: months first with the day pinned, then the seconds; a date starts at its first moment.
    private static XdmItem Move(in XdmItem moment, in XdmItem duration, bool subtract, bool xsd11)
    {
        _ = moment.TryGetBigTemporal(out var value);
        _ = duration.TryGetBigDuration(out var span);

        // Whole 400-year cycles are split off, so the addition of the rest cannot leave the 64-bit years of the timeline.
        var months = subtract ? -span.Months : span.Months;
        var seconds = subtract ? span.Seconds.Negate() : span.Seconds;
        var rest = DecimalArithmetic.Remainder(seconds, CycleSeconds).Value;
        var cycles = DecimalArithmetic.IntegerDivide(seconds, CycleSeconds).Value;

        var kind = value.Kind;
        var isTime = kind == XsdDateTimeKind.Time;
        var isDate = kind == XsdDateTimeKind.Date;
        var source = value.Reduced;
        var year =
            isTime ? 1972
            : value.Year.Sign < 0 && !xsd11 ? value.Year + 1
            : value.Year;
        var start = XsdBigDateTime.Normalize(
            XsdDateTime.Create(
                XsdDateTimeKind.DateTime,
                1972,
                isTime ? 12 : source.Month,
                isTime ? 31 : source.Day,
                isDate ? 0 : source.Hour,
                isDate ? 0 : source.Minute,
                isDate ? XsdDecimal.Zero : source.Second,
                source.TimezoneOffsetMinutes
            ),
            year
        );
        var sum = BigDateTimeTimeline.Add(XsdBigDuration.From(months, rest), in start);
        var moved = sum.Reduced;
        var result = sum.Year + (cycles * 400);
        return XdmItem.FromBigTemporal(
            XsdBigDateTime.Normalize(
                XsdDateTime.Create(
                    kind,
                    isTime ? 0 : moved.Year,
                    isTime ? 0 : moved.Month,
                    isTime ? 0 : moved.Day,
                    isDate ? 0 : moved.Hour,
                    isDate ? 0 : moved.Minute,
                    isDate ? XsdDecimal.Zero : moved.Second,
                    moved.TimezoneOffsetMinutes
                ),
                isTime ? BigInteger.Zero
                    : result.Sign <= 0 && !xsd11 ? result - 1
                    : result
            )
        );
    }

    private static XdmItem Scale(in XdmItem duration, in XdmItem number, bool divide)
    {
        _ = duration.TryGetBigDuration(out var span);
        _ = NumericPromotion.TryToDouble(in number, out var factor);
        if (double.IsNaN(factor))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOCA0005);
        }

        var kind = duration.Kind;
        if (double.IsInfinity(factor) && divide)
        {
            return Build(kind, BigInteger.Zero, XsdDecimal.Zero);
        }

        if (double.IsInfinity(factor) || (divide && factor == 0))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODT0002);
        }

        var exact = TemporalValues.ToDecimal(factor);
        var months = BigInteger.Zero;
        if (kind != XdmItemKind.DayTimeDuration)
        {
            var scaled = Scaled(new XsdDecimal(span.Months, 0), exact, divide);
            var whole = DecimalArithmetic.ToBigInteger(DecimalArithmetic.Round(scaled));
            months = whole.Success ? whole.Value : throw XPathErrors.Exception(XPathErrorCodes.FODT0002);
        }

        var seconds = XsdDecimal.Zero;
        if (kind != XdmItemKind.YearMonthDuration)
        {
            seconds = Scaled(span.Seconds, exact, divide);
            if (!divide)
            {
                seconds = DecimalArithmetic.RoundHalfToEven(seconds, DecimalArithmetic.DefaultFractionDigits);
            }
        }

        return Build(kind, months, seconds);
    }

    private static XsdDecimal Scaled(XsdDecimal value, XsdDecimal factor, bool divide)
    {
        if (!divide)
        {
            return value.Multiply(factor);
        }

        var quotient = DecimalArithmetic.Divide(value, factor);
        return quotient.Success ? quotient.Value : throw XPathErrors.Exception(XPathErrorCodes.FODT0002);
    }

    // The duration of the kind of the operand: a year-month duration keeps the months, a day-time duration the seconds, and an xs:duration both.
    private static XdmItem Build(XdmItemKind kind, BigInteger months, XsdDecimal seconds) =>
        kind switch
        {
            XdmItemKind.YearMonthDuration => YearMonth(months),
            XdmItemKind.DayTimeDuration => DayTime(seconds),
            _ => XdmItem.FromBigDuration(XsdBigDuration.From(months, seconds), DurationKind.Duration),
        };

    private static XdmItem YearMonth(BigInteger months) =>
        XdmItem.FromBigDuration(XsdBigDuration.From(months, XsdDecimal.Zero), DurationKind.YearMonth);

    private static XdmItem DayTime(XsdDecimal seconds) =>
        XdmItem.FromBigDuration(XsdBigDuration.From(BigInteger.Zero, seconds), DurationKind.DayTime);
}
