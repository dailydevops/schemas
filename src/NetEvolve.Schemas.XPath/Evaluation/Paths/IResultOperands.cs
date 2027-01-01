namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// An expression of a language layer above XPath whose result is the result of one of several operand expressions, such as a try/catch
/// expression; it is navigational (XPath 4.0, "Path operator") when all of those operands are.
/// </summary>
internal interface IResultOperands
{
    /// <summary>Gets the operands that can provide the result of the expression.</summary>
    IReadOnlyList<Expression> ResultOperands { get; }
}
