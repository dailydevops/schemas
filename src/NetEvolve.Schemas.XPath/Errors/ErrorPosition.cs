namespace NetEvolve.Schemas.XPath.Errors;

/// <summary>Where in a module of a host language an error was raised: the module, the line, and the column, both counted from one.</summary>
internal readonly struct ErrorPosition
{
    /// <summary>Initializes a new instance of the <see cref="ErrorPosition"/> struct.</summary>
    /// <param name="module">The location of the module, <see langword="null"/> when it has none.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    public ErrorPosition(string? module, int line, int column)
    {
        Module = module;
        Line = line;
        Column = column;
    }

    /// <summary>Gets the location of the module, <see langword="null"/> when it has none.</summary>
    public string? Module { get; }

    /// <summary>Gets the line, counted from one.</summary>
    public int Line { get; }

    /// <summary>Gets the column, counted from one.</summary>
    public int Column { get; }
}
