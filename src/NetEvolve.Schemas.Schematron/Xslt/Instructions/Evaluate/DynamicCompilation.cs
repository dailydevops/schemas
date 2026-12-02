namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The outcome of one run-time compile: the expression, or the problem that the compile reported.</summary>
internal sealed class DynamicCompilation
{
    internal DynamicCompilation(QueryExpression? expression, SchematronProblem problem)
    {
        Expression = expression;
        Problem = problem;
    }

    internal QueryExpression? Expression { get; }

    internal SchematronProblem Problem { get; }
}
