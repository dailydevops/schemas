namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>A level of the sort key that <see cref="UcaLevelReader"/> reads, in the order the levels are compared (UTS #10, 8.1).</summary>
internal enum UcaLevel
{
    /// <summary>The primary weights.</summary>
    Primary,

    /// <summary>The secondary weights.</summary>
    Secondary,

    /// <summary>The case level (UTS #35, Part 5): one weight per element with a primary weight, lowercase first.</summary>
    Case,

    /// <summary>The case level with uppercase first.</summary>
    CaseUpperFirst,

    /// <summary>The tertiary weights of the table.</summary>
    Tertiary,

    /// <summary>The tertiary weights without the case, after a case level compared it.</summary>
    TertiaryWithoutCase,

    /// <summary>The tertiary weights with uppercase before lowercase.</summary>
    TertiaryUpperFirst,

    /// <summary>With <c>alternate=shifted</c>: the primary weight of a variable element, the highest weight for every other one.</summary>
    Quaternary,
}
