namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>The opt-in <c>duration</c> and date and time descriptors over <see cref="XsdBigDuration"/> and <see cref="XsdBigDateTime"/>, so the ordered facets validate beyond the 17-digit cap (#2434).</summary>
/// <remarks>Limitation: not registered in the built-in registry, and the XPath functions still use the capped types.</remarks>
internal static class BigTemporalDatatypes
{
    internal static AtomicDescriptor<XsdBigDuration> Duration(XsdVersion version) =>
        new("duration", version, new BigDurationMapping());

    internal static AtomicDescriptor<XsdBigDateTime> DateTime(XsdDateTimeKind kind, XsdVersion version) =>
        new(kind.ToString(), version, new BigDateTimeMapping(kind));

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
