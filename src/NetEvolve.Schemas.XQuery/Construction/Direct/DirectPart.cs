namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A piece of element content or of an attribute value of a direct constructor: literal text, an enclosed expression, or a nested element.</summary>
internal sealed class DirectPart
{
    private DirectPart(string? text, bool boundary, Expression? expression, bool enclosed)
    {
        Text = text;
        IsBoundaryCandidate = boundary;
        Expression = expression;
        IsEnclosed = enclosed;
    }

    /// <summary>Gets the literal text, <see langword="null"/> for an expression.</summary>
    public string? Text { get; }

    /// <summary>
    /// Gets a value indicating that the text is whitespace only and has no character or entity reference, which makes it boundary whitespace
    /// when it stands between constructors, enclosed expressions, or the ends of the content (XQuery 1.0, section 3.7.1.4).
    /// </summary>
    public bool IsBoundaryCandidate { get; }

    /// <summary>Gets the enclosed expression or the nested element, <see langword="null"/> for text.</summary>
    public Expression? Expression { get; }

    /// <summary>Gets a value indicating an enclosed expression, as against a nested element.</summary>
    public bool IsEnclosed { get; }

    /// <summary>Creates a part of literal text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="boundaryCandidate">Whether the text is whitespace without any reference.</param>
    /// <returns>The part.</returns>
    public static DirectPart FromText(string text, bool boundaryCandidate) => new(text, boundaryCandidate, null, false);

    /// <summary>Creates a part of an enclosed expression.</summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The part.</returns>
    public static DirectPart FromEnclosed(Expression expression) => new(null, false, expression, true);

    /// <summary>Creates a part of a nested element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The part.</returns>
    public static DirectPart FromElement(Expression element) => new(null, false, element, false);
}
