namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Compilation;

/// <summary>
/// The filter expression of XPath 4.0: a predicate that gives a sequence of two or more numbers selects the items at those positions, so
/// <c>E[1 to 10]</c> keeps the first ten items (<see cref="PredicateTruth"/>). Under XPath 3.1 such a predicate has no effective boolean value.
/// </summary>
internal sealed class NumericSequenceFilterNode : FilterNode
{
    /// <summary>Initializes a new instance of the <see cref="NumericSequenceFilterNode"/> class.</summary>
    /// <param name="primary">The primary expression.</param>
    /// <param name="predicates">The predicates.</param>
    /// <param name="cutoff">The positional predicate that was split off the front of the predicates, <see langword="null"/> for none.</param>
    public NumericSequenceFilterNode(
        ExecutableNode primary,
        ExecutableNode[] predicates,
        PositionalCutoff? cutoff = null
    )
        : base(primary, predicates, cutoff) { }

    /// <inheritdoc />
    internal override bool SelectsByNumericSequence() => true;

    /// <inheritdoc />
    internal override bool EvaluatesOnlyTheCutoff() => true;
}
