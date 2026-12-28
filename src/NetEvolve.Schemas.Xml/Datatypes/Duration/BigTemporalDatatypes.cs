namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>The opt-in <c>duration</c> and date and time descriptors over <see cref="XsdBigDuration"/> and <see cref="XsdBigDateTime"/>, so the facets validate beyond the 17-digit cap (#2434).</summary>
/// <remarks>
/// The descriptors are additive: the built-in <c>duration</c> and date and time descriptors over <see cref="XsdDuration"/> and <see cref="XsdDateTime"/> are unchanged.
/// Facets restrict them as for any <see cref="AtomicDescriptor{TValue}"/>: <c>BoundFacet&lt;TValue&gt;</c>, <c>EnumerationFacet&lt;TValue&gt;</c>, and
/// <c>PatternFacet</c>, plus <see cref="Facets.Ordered.BigExplicitTimezoneFacet"/> for dateTime.
/// <see cref="BuiltInDatatypes.For(XsdVersion, bool)"/> gives a registry with these types in place of the capped ones.
/// Limitation: the XSD schema validation and the XPath functions still use the capped types.
/// </remarks>
public static class BigTemporalDatatypes
{
    internal static IReadOnlyList<DatatypeRegistration> Registrations { get; } =
    [
        new("duration", XsdVersion.V10, static r => Duration(r.Version)),
        new("yearMonthDuration", XsdVersion.V11, static r => Derive(r, "yearMonthDuration", DurationKind.YearMonth)),
        new("dayTimeDuration", XsdVersion.V11, static r => Derive(r, "dayTimeDuration", DurationKind.DayTime)),
        Register("dateTime", XsdDateTimeKind.DateTime),
        Register("date", XsdDateTimeKind.Date),
        Register("time", XsdDateTimeKind.Time),
        Register("gYear", XsdDateTimeKind.GYear),
        Register("gYearMonth", XsdDateTimeKind.GYearMonth),
        Register("gMonth", XsdDateTimeKind.GMonth),
        Register("gMonthDay", XsdDateTimeKind.GMonthDay),
        Register("gDay", XsdDateTimeKind.GDay),
        new("dateTimeStamp", XsdVersion.V11, static r => new AtomicDescriptor<XsdBigDateTime>(
            "dateTimeStamp",
            (AtomicDescriptor<XsdBigDateTime>)r.Get("dateTime"),
            null,
            [new BigExplicitTimezoneFacet(ExplicitTimezoneMode.Required)]
        )),
    ];

    private static DatatypeRegistration Register(string name, XsdDateTimeKind kind) =>
        new(name, XsdVersion.V10, r => new AtomicDescriptor<XsdBigDateTime>(
            name,
            r.Version,
            new BigDateTimeMapping(kind)
        ));

    // The shape of a derived duration type is checked by its mapping: DurationShapeFacet stops at the digit cap.
    private static AtomicDescriptor<XsdBigDuration> Derive(DatatypeRegistry registry, string name, DurationKind kind) =>
        new(name, registry.Get("duration"), new BigDurationMapping(kind), null, []);

    /// <summary>Creates the <c>duration</c> descriptor over <see cref="XsdBigDuration"/>.</summary>
    /// <param name="version">The XSD version whose rules the descriptor applies.</param>
    /// <returns>The descriptor; its order is the partial order of XSD 1.1 Part 2, section 3.3.6.2.</returns>
    public static AtomicDescriptor<XsdBigDuration> Duration(XsdVersion version) =>
        new("duration", version, new BigDurationMapping(DurationKind.Duration));

    /// <summary>Creates the descriptor of a date and time type over <see cref="XsdBigDateTime"/>.</summary>
    /// <param name="kind">The date and time type.</param>
    /// <param name="version">The XSD version whose rules the descriptor applies.</param>
    /// <returns>The descriptor; its order is the partial order of XSD 1.1 Part 2, section 3.3.7.4.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
    public static AtomicDescriptor<XsdBigDateTime> DateTime(XsdDateTimeKind kind, XsdVersion version)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)kind);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)kind, (int)XsdDateTimeKind.GDay);
        return new(kind.ToString(), version, new BigDateTimeMapping(kind));
    }

    private sealed class BigDurationMapping : ILexicalMapping<XsdBigDuration>, IFusedLexicalMapping<XsdBigDuration>
    {
        private readonly DurationKind _kind;

        public BigDurationMapping(DurationKind kind) => _kind = kind;

        public WhitespaceMode Whitespace => WhitespaceMode.Collapse;

        public bool IsOrdered => true;

        public DatatypeError Check(ReadOnlySpan<char> normalized, XsdVersion version, out int errorOffset) =>
            TryMap(normalized, Whitespace, version, out _, out errorOffset);

        public XsdBigDuration Map(ReadOnlySpan<char> normalized, WhitespaceMode mode, XsdVersion version) =>
            XsdBigDuration.Parse(normalized, _kind).Value;

        public DatatypeError TryMap(
            ReadOnlySpan<char> normalized,
            WhitespaceMode mode,
            XsdVersion version,
            out XsdBigDuration value,
            out int errorOffset
        )
        {
            var result = XsdBigDuration.Parse(normalized, _kind);
            value = result.Value;
            errorOffset = result.ErrorOffset;
            return result.Error;
        }

        public XsdOrder Compare(in XsdBigDuration a, in XsdBigDuration b, XsdVersion version) =>
            DurationOrder.Compare(in a, in b);

        public bool IsIdentical(in XsdBigDuration a, in XsdBigDuration b, XsdVersion version) => a.Equals(b);
    }

    private sealed class BigDateTimeMapping : ILexicalMapping<XsdBigDateTime>, IFusedLexicalMapping<XsdBigDateTime>
    {
        private readonly XsdDateTimeKind _kind;

        public BigDateTimeMapping(XsdDateTimeKind kind) => _kind = kind;

        public WhitespaceMode Whitespace => WhitespaceMode.Collapse;

        public bool IsOrdered => true;

        public DatatypeError Check(ReadOnlySpan<char> normalized, XsdVersion version, out int errorOffset) =>
            TryMap(normalized, Whitespace, version, out _, out errorOffset);

        public XsdBigDateTime Map(ReadOnlySpan<char> normalized, WhitespaceMode mode, XsdVersion version) =>
            XsdBigDateTime.Parse(normalized, _kind, version).Value;

        public DatatypeError TryMap(
            ReadOnlySpan<char> normalized,
            WhitespaceMode mode,
            XsdVersion version,
            out XsdBigDateTime value,
            out int errorOffset
        )
        {
            var result = XsdBigDateTime.Parse(normalized, _kind, version);
            value = result.Value;
            errorOffset = result.ErrorOffset;
            return result.Error;
        }

        public XsdOrder Compare(in XsdBigDateTime a, in XsdBigDateTime b, XsdVersion version) =>
            BigDateTimeTimeline.Compare(in a, in b);

        public bool IsIdentical(in XsdBigDateTime a, in XsdBigDateTime b, XsdVersion version) => a.Equals(b);
    }
}
