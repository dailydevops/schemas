namespace NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The values of the <c>maxVariable</c> parameter; each group includes the ones before it.</summary>
internal enum UcaMaxVariable
{
    /// <summary>Spaces and punctuation, the default.</summary>
    Punct,

    /// <summary>Spaces and controls only.</summary>
    Space,

    /// <summary>Spaces, punctuation, and symbols.</summary>
    Symbol,

    /// <summary>Spaces, punctuation, symbols, and currency symbols.</summary>
    Currency,
}
