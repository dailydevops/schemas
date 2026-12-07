namespace NetEvolve.Schemas.Xsd.Validation.Annotations;

/// <summary>The validation context and the schema error codes of one annotated node, which only the full post-schema-validation infoset keeps (#90).</summary>
internal readonly struct PsviDetail(int contextOrdinal, string[]? errorCodes)
{
    /// <summary>Gets the ordinal of the element at which the assessment that covers the node began, zero for none.</summary>
    public int ContextOrdinal { get; } = contextOrdinal;

    /// <summary>Gets the ids of the rules that the node itself violated, <see langword="null"/> for none.</summary>
    public string[]? ErrorCodes { get; } = errorCodes;
}
