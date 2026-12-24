namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The ordering mode of the prolog (XQuery 1.0, section 4.8); the default is <see cref="Ordered"/>.</summary>
internal enum OrderingMode
{
    /// <summary>Path expressions, unions, and FLWOR expressions keep the order that the specification gives them.</summary>
    Ordered,

    /// <summary>The processor may return these in an order of its choice.</summary>
    Unordered,
}
