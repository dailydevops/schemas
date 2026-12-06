namespace NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

/// <summary>The shape of an <see cref="XsdPrecisionDecimal"/>.</summary>
public enum XsdPrecisionDecimalKind
{
    /// <summary>A finite number, including zero and negative zero.</summary>
    Finite = 0,

    /// <summary>Positive infinity (<c>INF</c>).</summary>
    PositiveInfinity,

    /// <summary>Negative infinity (<c>-INF</c>).</summary>
    NegativeInfinity,

    /// <summary>Not a number (<c>NaN</c>).</summary>
    NaN,
}
