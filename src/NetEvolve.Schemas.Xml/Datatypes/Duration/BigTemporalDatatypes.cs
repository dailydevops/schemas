namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>The opt-in <c>duration</c> and date and time descriptors over <see cref="XsdBigDuration"/> and <see cref="XsdBigDateTime"/>, so the facets validate beyond the 17-digit cap (#2434).</summary>
/// <remarks>
/// The descriptors are additive: the built-in <c>duration</c> and date and time descriptors over <see cref="XsdDuration"/> and <see cref="XsdDateTime"/> are unchanged.
/// Facets restrict them as for any <see cref="AtomicDescriptor{TValue}"/>: <c>BoundFacet&lt;TValue&gt;</c>, <c>EnumerationFacet&lt;TValue&gt;</c>, and
/// <c>PatternFacet</c>, plus <see cref="Facets.Ordered.BigExplicitTimezoneFacet"/> for dateTime.
/// Limitation: not registered in the built-in registry, the order and the addition stay internal, and the XPath functions still use the capped types.
/// </remarks>
public static class BigTemporalDatatypes
{
    /// <summary>Creates the <c>duration</c> descriptor over <see cref="XsdBigDuration"/>.</summary>
    /// <param name="version">The XSD version whose rules the descriptor applies.</param>
    /// <returns>The descriptor; its order is the partial order of XSD 1.1 Part 2, section 3.3.6.2.</returns>
    public static AtomicDescriptor<XsdBigDuration> Duration(XsdVersion version) =>
        new("duration", version, new BigDurationMapping());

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
        public WhitespaceMode Whitespace => WhitespaceMode.Collapse;

        public bool IsOrdered => true;

        public DatatypeError Check(ReadOnlySpan<char> normalized, XsdVersion version, out int errorOffset) =>
            TryMap(normalized, Whitespace, version, out _, out errorOffset);

        public XsdBigDuration Map(ReadOnlySpan<char> normalized, WhitespaceMode mode, XsdVersion version) =>
            XsdBigDuration.Parse(normalized).Value;

        public DatatypeError TryMap(
            ReadOnlySpan<char> normalized,
            WhitespaceMode mode,
            XsdVersion version,
            out XsdBigDuration value,
            out int errorOffset
        )
        {
            var result = XsdBigDuration.Parse(normalized);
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
