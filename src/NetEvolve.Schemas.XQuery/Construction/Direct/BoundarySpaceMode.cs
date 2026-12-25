namespace NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>The boundary-space policy of the prolog (XQuery 1.0, section 4.3).</summary>
internal enum BoundarySpaceMode
{
    /// <summary>Boundary whitespace is dropped; the default.</summary>
    Strip = 0,

    /// <summary>Boundary whitespace is kept as text.</summary>
    Preserve,
}
