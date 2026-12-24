namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The construction mode of the prolog (XQuery 1.0, section 4.6); the default is <see cref="Strip"/>.</summary>
internal enum ConstructionMode
{
    /// <summary>Constructed elements and attributes are untyped.</summary>
    Strip,

    /// <summary>Constructed elements and attributes keep the types of their content.</summary>
    Preserve,
}
