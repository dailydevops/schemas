namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>The variety of a simple type (XML Schema Part 2, 4.1.1).</summary>
public enum XPathSchemaTypeVariety
{
    /// <summary>An atomic type: a restriction of a primitive type.</summary>
    Atomic = 0,

    /// <summary>A list type.</summary>
    List = 1,

    /// <summary>A union type.</summary>
    Union = 2,
}
