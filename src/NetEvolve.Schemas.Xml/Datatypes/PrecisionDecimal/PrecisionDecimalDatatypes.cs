namespace NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;

/// <summary>The built-in <c>xs:precisionDecimal</c> type, an implementation-defined primitive of XSD 1.1 only (W3C note "An XSD datatype for IEEE floating-point decimal").</summary>
/// <remarks>Limitations: the lexical forms are capped at <see cref="XsdPrecisionDecimal.DefaultMaxDigits"/> digits; <c>NaN</c> is incomparable with itself, so a NaN bound or enumeration member never matches in the order, only by identity.</remarks>
internal static class PrecisionDecimalDatatypes
{
    internal static IReadOnlyList<DatatypeRegistration> Registrations { get; } =
    [
        new("precisionDecimal", XsdVersion.V11, static r => new AtomicDescriptor<XsdPrecisionDecimal>(
            "precisionDecimal",
            r.Version,
            new PrecisionDecimalMapping()
        )),
    ];

    private sealed class PrecisionDecimalMapping : ILexicalMapping<XsdPrecisionDecimal>
    {
        public WhitespaceMode Whitespace => WhitespaceMode.Collapse;

        public bool IsOrdered => true;

        public DatatypeError Check(ReadOnlySpan<char> normalized, XsdVersion version, out int errorOffset)
        {
            var result = XsdPrecisionDecimal.Parse(normalized);
            errorOffset = result.ErrorOffset;
            return result.Error;
        }

        public XsdPrecisionDecimal Map(ReadOnlySpan<char> normalized, WhitespaceMode mode, XsdVersion version) =>
            XsdPrecisionDecimal.Parse(normalized).Value;

        public XsdOrder Compare(in XsdPrecisionDecimal a, in XsdPrecisionDecimal b, XsdVersion version) =>
            XsdPrecisionDecimal.Compare(in a, in b);

        public bool IsIdentical(in XsdPrecisionDecimal a, in XsdPrecisionDecimal b, XsdVersion version) => a.Equals(b);
    }
}
