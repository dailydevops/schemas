namespace NetEvolve.Schemas.XPath.Evaluation.Temporal;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The registration file of this folder: the entries of the date, time, and duration types in the arithmetic and the comparison
/// operator tables (XPath 2.0, B.2), added to the tables next to the numeric entries, without a change to the numeric code.
/// </summary>
/// <remarks>
/// <para>
/// Arithmetic: <c>+</c> and <c>-</c> for two durations of one subtype, for a date or a dateTime with either subtype, and for a time with
/// <c>xs:dayTimeDuration</c> (the moment first for <c>-</c>); <c>-</c> for two moments of one type; <c>*</c> and <c>div</c> for a
/// duration of either subtype and a number, and <c>div</c> for two durations of one subtype. Every other pair has no entry, so the
/// evaluation raises XPTY0004: the sum of two dates, any operation on <c>xs:duration</c>, a year-month with a day-time duration, and
/// <c>idiv</c> and <c>mod</c>.
/// </para>
/// <para>
/// Comparison: the six relations for <c>xs:dateTime</c>, <c>xs:date</c>, <c>xs:time</c>, <c>xs:yearMonthDuration</c>, and
/// <c>xs:dayTimeDuration</c>; <c>eq</c> and <c>ne</c> for <c>xs:duration</c> and the five Gregorian types. A year-month and a day-time
/// duration are durations, so their equality finds the row of <c>xs:duration</c> by subtype substitution, and an ordering of them has no
/// row.
/// </para>
/// <para>
/// Only the rows that read the implicit timezone are registered with the dynamic context; the others are registered without it. The
/// implementations are those of <see cref="TemporalArithmetic"/> and <see cref="TemporalComparison"/>.
/// </para>
/// </remarks>
internal static class TemporalOperators
{
    private static readonly XdmTypeId[] Durations = [XdmTypeId.YearMonthDuration, XdmTypeId.DayTimeDuration];

    private static readonly XdmTypeId[] Numbers =
    [
        XdmTypeId.XsInteger,
        XdmTypeId.XsDecimal,
        XdmTypeId.XsFloat,
        XdmTypeId.XsDouble,
    ];

    private static readonly XdmTypeId[] Moments = [XdmTypeId.DateTime, XdmTypeId.Date, XdmTypeId.Time];

    private static readonly XdmTypeId[] Gregorian =
    [
        XdmTypes.Get("gYearMonth"),
        XdmTypes.Get("gYear"),
        XdmTypes.Get("gMonthDay"),
        XdmTypes.Get("gDay"),
        XdmTypes.Get("gMonth"),
    ];

    /// <summary>Registers the arithmetic entries of the date, time, and duration types.</summary>
    /// <param name="table">The table.</param>
    /// <param name="unboundedTemporal">Whether a result beyond the cap is computed on the unbounded types instead of raised.</param>
    /// <param name="scaledDurations">Whether <c>*</c> and <c>div</c> also take an <c>xs:duration</c> and a number, as XPath 4.0 does.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">An entry is already registered.</exception>
    public static void Register(
        ArithmeticOperatorTable table,
        bool unboundedTemporal = false,
        bool scaledDurations = false
    )
    {
        ArgumentNullException.ThrowIfNull(table);

        foreach (var duration in Durations)
        {
            Add(table, unboundedTemporal, ArithmeticOperator.Add, duration, duration, TemporalArithmetic.AddDurations);
            Add(
                table,
                unboundedTemporal,
                ArithmeticOperator.Subtract,
                duration,
                duration,
                TemporalArithmetic.SubtractDurations
            );
            Add(
                table,
                unboundedTemporal,
                ArithmeticOperator.Divide,
                duration,
                duration,
                TemporalArithmetic.DivideDurations
            );
            foreach (var number in Numbers)
            {
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Multiply,
                    duration,
                    number,
                    TemporalArithmetic.MultiplyDuration
                );
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Multiply,
                    number,
                    duration,
                    TemporalArithmetic.MultiplyDuration
                );
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Divide,
                    duration,
                    number,
                    TemporalArithmetic.DivideDuration
                );
            }
        }

        if (scaledDurations)
        {
            foreach (var number in Numbers)
            {
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Multiply,
                    XdmTypeId.Duration,
                    number,
                    TemporalArithmetic.MultiplyDuration
                );
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Multiply,
                    number,
                    XdmTypeId.Duration,
                    TemporalArithmetic.MultiplyDuration
                );
                Add(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Divide,
                    XdmTypeId.Duration,
                    number,
                    TemporalArithmetic.DivideDuration
                );
            }
        }

        foreach (var moment in Moments)
        {
            // A time takes a day-time duration only, a date and a dateTime take both subtypes.
            foreach (var duration in Durations)
            {
                if (moment == XdmTypeId.Time && duration == XdmTypeId.YearMonthDuration)
                {
                    continue;
                }

                // The year numbering is a dynamic setting of the run (XPath 4.0 follows XML Schema 1.1), so these rows read the context.
                AddContextual(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Add,
                    moment,
                    duration,
                    static (in a, in b, context) => TemporalArithmetic.AddToMoment(in a, in b, YearNumbering.Xsd11)
                );
                AddContextual(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Add,
                    duration,
                    moment,
                    static (in a, in b, context) => TemporalArithmetic.AddToMoment(in a, in b, YearNumbering.Xsd11)
                );
                AddContextual(
                    table,
                    unboundedTemporal,
                    ArithmeticOperator.Subtract,
                    moment,
                    duration,
                    static (in a, in b, context) =>
                        TemporalArithmetic.SubtractFromMoment(in a, in b, YearNumbering.Xsd11)
                );
            }

            AddContextual(
                table,
                unboundedTemporal,
                ArithmeticOperator.Subtract,
                moment,
                moment,
                TemporalArithmetic.SubtractMoments
            );
        }
    }

    /// <summary>Registers the comparison entries of the date, time, and duration types.</summary>
    /// <param name="table">The table.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">An entry is already registered.</exception>
    public static void Register(ComparisonOperatorTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        for (var relation = ComparisonRelation.Equal; relation <= ComparisonRelation.GreaterThanOrEqual; relation++)
        {
            foreach (var moment in Moments)
            {
                table.RegisterContextual(relation, moment, moment, TemporalComparison.CompareMoments);
            }

            foreach (var duration in Durations)
            {
                table.Register(relation, duration, duration, TemporalComparison.CompareDurations);
            }
        }

        // The types without an order: xs:duration is partially ordered and the Gregorian types are ordered by XML Schema only, so XPath 2.0 maps eq and ne.
        foreach (var relation in new[] { ComparisonRelation.Equal, ComparisonRelation.NotEqual })
        {
            table.Register(relation, XdmTypeId.Duration, XdmTypeId.Duration, TemporalComparison.CompareDurations);
            foreach (var type in Gregorian)
            {
                table.RegisterContextual(relation, type, type, TemporalComparison.CompareMoments);
            }
        }
    }

    /// <summary>Registers the ordering relations that XPath 4.0 defines for <c>xs:duration</c> (also against the two subtypes, which substitute for it) and for the five Gregorian types, in a table that holds the entries of XPath 3.1.</summary>
    /// <param name="table">The table.</param>
    /// <remarks>A duration is ordered by its months and then its seconds, a Gregorian value by its start on the timeline in the implicit timezone when it has none (XPath 4.0, 3.7.2, which defines a value comparison by <c>fn:compare</c>).</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">An entry is already registered.</exception>
    public static void RegisterOrdering(ComparisonOperatorTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        for (var relation = ComparisonRelation.LessThan; relation <= ComparisonRelation.GreaterThanOrEqual; relation++)
        {
            table.Register(relation, XdmTypeId.Duration, XdmTypeId.Duration, TemporalComparison.CompareDurations);
            foreach (var type in Gregorian)
            {
                table.RegisterContextual(relation, type, type, TemporalComparison.CompareMoments);
            }
        }
    }

    private static void Add(
        ArithmeticOperatorTable table,
        bool unboundedTemporal,
        ArithmeticOperator @operator,
        XdmTypeId left,
        XdmTypeId right,
        BinaryOperatorImplementation implementation
    )
    {
        if (unboundedTemporal)
        {
            AddContextual(table, true, @operator, left, right, (in a, in b, _) => implementation(in a, in b));
        }
        else
        {
            table.Register(@operator, left, right, implementation);
        }
    }

    private static void AddContextual(
        ArithmeticOperatorTable table,
        bool unboundedTemporal,
        ArithmeticOperator @operator,
        XdmTypeId left,
        XdmTypeId right,
        ContextBinaryOperatorImplementation implementation
    ) =>
        table.RegisterContextual(
            @operator,
            left,
            right,
            unboundedTemporal
                ? (in a, in b, context) => BigTemporalArithmetic.Retry(implementation, @operator, in a, in b, context)
                : implementation
        );
}
