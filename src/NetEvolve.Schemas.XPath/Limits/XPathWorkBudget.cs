namespace NetEvolve.Schemas.XPath.Limits;

using System;

/// <summary>
/// The work budget of a run: the units that evaluations charge for visited nodes, function calls, and iterations, summed over every
/// evaluation that shares the instance. Not thread-safe: use one budget per run.
/// </summary>
public sealed class XPathWorkBudget
{
    /// <summary>Initializes a new instance of the <see cref="XPathWorkBudget"/> class.</summary>
    /// <param name="limit">The number of units the run may spend; spending more exhausts the budget.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is negative.</exception>
    public XPathWorkBudget(long limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        Limit = limit;
    }

    /// <summary>Gets the number of units the run may spend.</summary>
    public long Limit { get; }

    /// <summary>Gets the number of units charged so far.</summary>
    public long Used { get; private set; }

    /// <summary>Gets a value indicating whether more than <see cref="Limit"/> units were charged.</summary>
    public bool IsExhausted => Used > Limit;

    /// <summary>Charges units to the budget.</summary>
    /// <param name="units">The number of units, not negative.</param>
    /// <returns><see langword="true"/> while the budget is not exhausted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="units"/> is negative.</exception>
    public bool Charge(long units)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(units);

        Used += units;
        return Used <= Limit;
    }
}
