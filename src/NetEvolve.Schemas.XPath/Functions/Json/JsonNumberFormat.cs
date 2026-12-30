namespace NetEvolve.Schemas.XPath.Functions.Json;

/// <summary>The <c>number-format</c> option of <c>fn:parse-json</c> (Functions and Operators 4.0): the type of a JSON number.</summary>
internal enum JsonNumberFormat
{
    /// <summary>Every number is an <c>xs:double</c>.</summary>
    Double,

    /// <summary>Every number is an <c>xs:decimal</c>, or an <c>xs:integer</c> when it has no fractional part.</summary>
    Decimal,

    /// <summary>A number without an exponent is an <c>xs:decimal</c> or <c>xs:integer</c>, one with an exponent an <c>xs:double</c>.</summary>
    Adaptive,
}
