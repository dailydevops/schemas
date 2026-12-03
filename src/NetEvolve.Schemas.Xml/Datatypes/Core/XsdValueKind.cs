#pragma warning disable CA1028, CA1720 // Proposed shape (#413): byte is the fixed underlying type and the members mirror the XSD datatype names.

namespace NetEvolve.Schemas.Xml.Datatypes.Core;

/// <summary>The shape that an <see cref="XsdValue"/> holds.</summary>
public enum XsdValueKind : byte
{
    /// <summary>No value; the state of <see langword="default"/>.</summary>
    None = 0,

    /// <summary>An <c>xs:boolean</c> value (<see cref="bool"/>).</summary>
    Boolean = 1,

    /// <summary>An <c>xs:float</c> value (<see cref="float"/>).</summary>
    Single = 2,

    /// <summary>An <c>xs:double</c> value (<see cref="double"/>).</summary>
    Double = 3,

    /// <summary>An <c>xs:integer</c> value or a type derived from it (<see cref="Numeric.XsdInteger"/>).</summary>
    Integer = 4,

    /// <summary>An <c>xs:decimal</c> value (<see cref="Decimals.XsdDecimal"/>).</summary>
    Decimal = 5,

    /// <summary>A date and time value of any of the seven timeline types (<see cref="DateTime.XsdDateTime"/>).</summary>
    DateTime = 6,

    /// <summary>An <c>xs:duration</c> value or a type derived from it (<see cref="Duration.XsdDuration"/>).</summary>
    Duration = 7,

    /// <summary>A <c>hexBinary</c> or <c>base64Binary</c> value (<see cref="Binary.XsdBinary"/>).</summary>
    Binary = 8,

    /// <summary>A string-like value that is a view of the caller's span (<see cref="Strings.XsdString"/>), for example <see cref="string"/> or <c>anyURI</c>.</summary>
    String = 9,

    /// <summary>A lexical-only value that is a view of the caller's span (<see cref="Contracts.TextRange"/>), for example <c>QName</c> or <c>NOTATION</c>.</summary>
    Text = 10,

    /// <summary>A list value (<see cref="XsdList"/>): the range of the lexical form and the item count.</summary>
    List = 11,

    /// <summary>A union value (<see cref="XsdUnion"/>): the range of the lexical form and the accepting member index.</summary>
    Union = 12,
}
