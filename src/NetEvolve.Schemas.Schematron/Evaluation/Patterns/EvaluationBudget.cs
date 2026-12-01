namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// The run-wide evaluation budget (design #150 EP-16, P-X5): the units charged for visited nodes and rule firings, summed over
/// every evaluation that shares the instance. It wraps one <see cref="XPathWorkBudget"/>, which the XPath evaluations of the run
/// charge as well (nodes an axis step visits, function calls, iterations), so a run spends one shared budget. Operators are not
/// charged on their own: each costs a constant amount per evaluation, which the charged nodes, calls, and iterations already bound.
/// Not thread-safe: one budget per run.
/// </summary>
internal sealed class EvaluationBudget
{
    /// <summary>Initializes a new instance of the <see cref="EvaluationBudget"/> class.</summary>
    /// <param name="limit">The number of units the run may spend; spending more exhausts the budget.</param>
    internal EvaluationBudget(long limit) => Work = new XPathWorkBudget(limit);

    /// <summary>Gets the XPath work budget that shares the units of this budget.</summary>
    internal XPathWorkBudget Work { get; }

    /// <summary>Gets the number of units the run may spend.</summary>
    internal long Limit => Work.Limit;

    /// <summary>Gets the number of units charged so far.</summary>
    internal long Used => Work.Used;

    /// <summary>Gets a value indicating whether more than <see cref="Limit"/> units were charged.</summary>
    internal bool IsExhausted => Work.IsExhausted;

    /// <summary>Charges units to the budget.</summary>
    /// <param name="units">The number of units, not negative.</param>
    /// <returns><see langword="true"/> while the budget is not exhausted; otherwise <see langword="false"/>.</returns>
    internal bool Charge(long units) => Work.Charge(units);
}
