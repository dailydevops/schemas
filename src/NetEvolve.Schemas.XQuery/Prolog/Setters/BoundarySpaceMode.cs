namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The boundary-space policy of the prolog (XQuery 1.0, section 4.3); the default is <see cref="Strip"/>.</summary>
internal enum BoundarySpaceMode
{
    /// <summary>Boundary whitespace in element content is removed.</summary>
    Strip,

    /// <summary>Boundary whitespace in element content is kept.</summary>
    Preserve,
}
