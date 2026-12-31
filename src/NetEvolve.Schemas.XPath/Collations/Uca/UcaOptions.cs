namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The parameters of a Unicode collation URI that change how the weights are read and compared.</summary>
internal record struct UcaOptions
{
    /// <summary>Gets or sets how variable elements count (<c>alternate</c>).</summary>
    public UcaAlternate Alternate { get; set; }

    /// <summary>Gets or sets the highest group of characters that is variable (<c>maxVariable</c>).</summary>
    public UcaMaxVariable MaxVariable { get; set; }

    /// <summary>Gets or sets whether runs of decimal digits compare by their value (<c>numeric=yes</c>).</summary>
    public bool Numeric { get; set; }

    /// <summary>Gets or sets whether the secondary weights compare from the end (<c>backwards=yes</c>).</summary>
    public bool Backwards { get; set; }

    /// <summary>Gets or sets the script reordering (<c>reorder</c>), <see langword="null"/> for the order of the table.</summary>
    public UcaReorder? Reorder { get; set; }
}
