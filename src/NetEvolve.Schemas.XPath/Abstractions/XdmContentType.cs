namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The atomic type that <c>fn:element-to-map</c> selects for the value of a node of a simple type.</summary>
internal enum XdmContentType
{
    /// <summary>Any type that is derived from none of the others.</summary>
    String,

    /// <summary>A type derived from <c>xs:boolean</c>.</summary>
    Boolean,

    /// <summary>A type derived from <c>xs:integer</c>.</summary>
    Integer,

    /// <summary>A type derived from <c>xs:decimal</c> and not from <c>xs:integer</c>.</summary>
    Decimal,

    /// <summary>A type derived from <c>xs:float</c> or <c>xs:double</c>.</summary>
    Double,
}
