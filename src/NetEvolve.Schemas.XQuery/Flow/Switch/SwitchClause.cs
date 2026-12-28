namespace NetEvolve.Schemas.XQuery.Flow.Switch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A case clause of a switch expression (XQuery 3.0, section 3.16): one or more case operands and the return expression they share.</summary>
/// <param name="location">The offset and length of the clause in the query text.</param>
/// <param name="operands">The case operands in source order, at least one.</param>
/// <param name="result">The return expression.</param>
internal sealed class SwitchClause(SourceSpan location, IReadOnlyList<Expression> operands, Expression result)
{
    /// <summary>Gets the offset and length of the clause in the query text.</summary>
    public SourceSpan Location { get; } = location;

    /// <summary>Gets the case operands in source order.</summary>
    public IReadOnlyList<Expression> Operands { get; } = operands;

    /// <summary>Gets the return expression.</summary>
    public Expression Result { get; } = result;
}
