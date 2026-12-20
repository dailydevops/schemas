namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The strength of a Unicode collation (UTS #10, 8.1): the highest level of the sort key that is compared.</summary>
internal enum UcaStrength
{
    /// <summary>Base letters only: case and accents do not count.</summary>
    Primary = 1,

    /// <summary>Base letters and accents: case does not count.</summary>
    Secondary = 2,

    /// <summary>Base letters, accents, and case; the default of the specification.</summary>
    Tertiary = 3,

    /// <summary>
    /// The fourth level. With <c>alternate=non-ignorable</c>, the only variable weighting supported, it has nothing to compare, so it
    /// behaves as <see cref="Tertiary"/>.
    /// </summary>
    Quaternary = 4,

    /// <summary>All levels, then the code points of the canonical decomposition (NFD) of the strings (UTS #10, 8.1).</summary>
    Identical = 5,
}
