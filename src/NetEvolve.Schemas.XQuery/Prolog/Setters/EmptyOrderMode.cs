namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The default for an empty ordering key of the prolog (XQuery 1.0, section 4.9); the default of this engine is <see cref="Least"/>.</summary>
internal enum EmptyOrderMode
{
    /// <summary>An empty key sorts as the least value.</summary>
    Least,

    /// <summary>An empty key sorts as the greatest value.</summary>
    Greatest,
}
