namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The <c>caseFirst</c> parameter of a Unicode collation (UTS #35, Part 5): which case sorts first when only the case differs.</summary>
internal enum UcaCaseFirst
{
    /// <summary>The order of the table: lowercase before uppercase.</summary>
    Off = 0,

    /// <summary>Uppercase before lowercase.</summary>
    Upper = 1,

    /// <summary>Lowercase before uppercase; the same order as <see cref="Off"/> for this table.</summary>
    Lower = 2,
}
