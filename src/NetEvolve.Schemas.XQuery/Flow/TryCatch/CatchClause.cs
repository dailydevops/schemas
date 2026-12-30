namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A <see langword="catch"/> clause of a try/catch expression (XQuery 3.0, section 3.15): the name tests of the errors it handles and its expression.</summary>
/// <param name="location">The offset and length of the clause in the query text.</param>
/// <param name="tests">The name tests, at least one.</param>
/// <param name="result">The expression that is evaluated for a matching error.</param>
internal sealed class CatchClause(SourceSpan location, IReadOnlyList<CatchNameTest> tests, Expression result)
{
    /// <summary>Gets the offset and length of the clause in the query text.</summary>
    public SourceSpan Location { get; } = location;

    /// <summary>Gets the name tests.</summary>
    public IReadOnlyList<CatchNameTest> Tests { get; } = tests;

    /// <summary>Gets the expression of the clause.</summary>
    public Expression Result { get; } = result;
}
