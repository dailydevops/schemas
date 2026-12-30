namespace NetEvolve.Schemas.XQuery.Flwor.Window;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The start or the end condition of a window clause (XQuery 3.0, section 3.10.4): the optional variables for the current item, its position, the item before it, and the item after it,
/// and the expression after <see langword="when"/>. Under XQuery 4.0 the expression is optional and an absent one stands for <c>true()</c>, and so does the whole start clause, which then binds no variables.
/// </summary>
internal sealed class WindowCondition
{
    /// <summary>Initializes a new instance of the <see cref="WindowCondition"/> class.</summary>
    /// <param name="current">The variable of the current item, or <see langword="null"/>.</param>
    /// <param name="position">The positional variable, or <see langword="null"/>.</param>
    /// <param name="previous">The variable of the previous item, or <see langword="null"/>.</param>
    /// <param name="next">The variable of the next item, or <see langword="null"/>.</param>
    /// <param name="when">The expression after <see langword="when"/>, or <see langword="null"/> when there is none and the condition is <c>true()</c>.</param>
    public WindowCondition(
        QualifiedName? current,
        QualifiedName? position,
        QualifiedName? previous,
        QualifiedName? next,
        Expression? when
    )
    {
        Current = current;
        Position = position;
        Previous = previous;
        Next = next;
        When = when;
    }

    /// <summary>Gets the variable of the current item, or <see langword="null"/>.</summary>
    public QualifiedName? Current { get; }

    /// <summary>Gets the positional variable, or <see langword="null"/>.</summary>
    public QualifiedName? Position { get; }

    /// <summary>Gets the variable of the previous item, or <see langword="null"/>.</summary>
    public QualifiedName? Previous { get; }

    /// <summary>Gets the variable of the next item, or <see langword="null"/>.</summary>
    public QualifiedName? Next { get; }

    /// <summary>Gets the expression after <see langword="when"/>, or <see langword="null"/> when there is none and the condition is <c>true()</c>.</summary>
    public Expression? When { get; }
}
