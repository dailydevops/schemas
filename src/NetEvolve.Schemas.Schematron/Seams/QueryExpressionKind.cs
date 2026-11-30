namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>What an expression is used for.</summary>
internal enum QueryExpressionKind : byte
{
    /// <summary>A <c>test</c>.</summary>
    Boolean = 0,

    /// <summary>A <see langword="select"/>, <c>path</c>, <see langword="let"/> value, or dynamic attribute.</summary>
    Value = 1,

    /// <summary>A <c>subject</c>.</summary>
    Nodes = 2,

    /// <summary>
    /// An expression that evaluates to a function item (<c>on-duplicates</c> of <c>xsl:map</c>). The binding may accept function items
    /// here that its other kinds do not; the item is called through <see cref="IXsltFunctionItemRun"/>.
    /// </summary>
    FunctionItem = 3,
}
