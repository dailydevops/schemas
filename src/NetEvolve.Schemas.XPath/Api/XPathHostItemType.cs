namespace NetEvolve.Schemas.XPath.Api;

#pragma warning disable CA1720 // The members name the XML Schema types, as the XPath type syntax does.

/// <summary>The item type of a declared parameter of a host function; the function conversion rules (XPath 2.0, 3.1.5) apply to it.</summary>
public enum XPathHostItemType
{
    /// <summary><c>item()</c>: every item passes unchanged.</summary>
    Item = 0,

    /// <summary><c>node()</c>: every item must be a node.</summary>
    Node = 1,

    /// <summary><c>xs:anyAtomicType</c>: atomization only.</summary>
    AnyAtomic = 2,

    /// <summary>Integer, decimal, float, or double, without promotion; <c>xs:untypedAtomic</c> is cast to <c>xs:double</c>.</summary>
    Numeric = 3,

    /// <summary><c>xs:untypedAtomic</c>.</summary>
    UntypedAtomic = 4,

    /// <summary><c>xs:string</c>.</summary>
    String = 5,

    /// <summary><c>xs:boolean</c>.</summary>
    Boolean = 6,

    /// <summary><c>xs:integer</c>.</summary>
    Integer = 7,

    /// <summary><c>xs:decimal</c>.</summary>
    Decimal = 8,

    /// <summary><c>xs:float</c>.</summary>
    Float = 9,

    /// <summary><c>xs:double</c>.</summary>
    Double = 10,

    /// <summary><c>xs:anyURI</c>.</summary>
    AnyUri = 11,

    /// <summary><c>xs:dateTime</c>.</summary>
    DateTime = 12,

    /// <summary><c>xs:date</c>.</summary>
    Date = 13,

    /// <summary><c>xs:time</c>.</summary>
    Time = 14,

    /// <summary><c>xs:duration</c>.</summary>
    Duration = 15,

    /// <summary><c>xs:yearMonthDuration</c>.</summary>
    YearMonthDuration = 16,

    /// <summary><c>xs:dayTimeDuration</c>.</summary>
    DayTimeDuration = 17,
}
