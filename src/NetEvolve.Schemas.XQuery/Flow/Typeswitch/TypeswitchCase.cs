namespace NetEvolve.Schemas.XQuery.Flow.Typeswitch;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A <see langword="case"/> clause of a typeswitch expression (XQuery 1.0, section 3.12.2): the optional variable, the one sequence type, and the return expression.</summary>
/// <param name="location">The offset and length of the clause in the query text.</param>
/// <param name="variable">The variable that the operand value is bound to in the return expression, or <see langword="null"/>.</param>
/// <param name="type">The sequence type that the operand value is matched against.</param>
/// <param name="result">The return expression.</param>
internal sealed class TypeswitchCase(SourceSpan location, QualifiedName? variable, SequenceType type, Expression result)
{
    /// <summary>Gets the offset and length of the clause in the query text.</summary>
    public SourceSpan Location { get; } = location;

    /// <summary>Gets the variable of the clause, or <see langword="null"/>.</summary>
    public QualifiedName? Variable { get; } = variable;

    /// <summary>Gets the sequence type.</summary>
    public SequenceType Type { get; } = type;

    /// <summary>Gets the return expression.</summary>
    public Expression Result { get; } = result;
}
