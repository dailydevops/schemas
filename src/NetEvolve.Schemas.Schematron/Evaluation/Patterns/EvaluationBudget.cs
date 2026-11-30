namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

/// <summary>
/// The run-wide evaluation budget (design #150 EP-16, P-X5): the units charged for visited nodes and rule firings, summed over
/// every evaluation that shares the instance. Not thread-safe: one budget per run.
/// </summary>
internal sealed class EvaluationBudget
{
    /// <summary>Initializes a new instance of the <see cref="EvaluationBudget"/> class.</summary>
    /// <param name="limit">The number of units the run may spend; spending more exhausts the budget.</param>
    internal EvaluationBudget(long limit) => Limit = limit;

    /// <summary>Gets the number of units the run may spend.</summary>
    internal long Limit { get; }

    /// <summary>Gets the number of units charged so far.</summary>
    internal long Used { get; private set; }

    /// <summary>Gets a value indicating whether more than <see cref="Limit"/> units were charged.</summary>
    internal bool IsExhausted => Used > Limit;

    /// <summary>Charges units to the budget.</summary>
    /// <param name="units">The number of units, not negative.</param>
    /// <returns><see langword="true"/> while the budget is not exhausted; otherwise <see langword="false"/>.</returns>
    internal bool Charge(long units)
    {
        Used += units;
        return Used <= Limit;
    }
}
