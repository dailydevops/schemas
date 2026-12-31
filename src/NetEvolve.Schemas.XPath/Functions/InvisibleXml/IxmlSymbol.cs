namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

/// <summary>A symbol of a production: a nonterminal (<see cref="Id"/> at least zero) or a terminal (the complement of the index into the terminals).</summary>
internal readonly struct IxmlSymbol(int id, IxmlRole role)
{
    /// <summary>Gets the nonterminal number, or the complement of the terminal index.</summary>
    internal int Id { get; } = id;

    /// <summary>Gets what the symbol contributes to the output.</summary>
    internal IxmlRole Role { get; } = role;

    /// <summary>Gets a value indicating whether the symbol is a terminal.</summary>
    internal bool IsTerminal => Id < 0;
}
