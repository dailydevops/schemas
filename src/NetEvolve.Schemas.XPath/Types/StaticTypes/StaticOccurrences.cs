namespace NetEvolve.Schemas.XPath.Types.StaticTypes;

using System;

/// <summary>
/// The occurrence arithmetic of the static types. An occurrence is a pair of bounds: the minimum is 0 or 1 and the maximum is 0, 1, or
/// "many" (any count above one), so the five values are closed under the operations here.
/// </summary>
internal static class StaticOccurrences
{
    private const int Many = 2;

    /// <summary>Gets the minimum count: 0 or 1.</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns>The smallest count that the occurrence allows.</returns>
    internal static int Minimum(StaticOccurrence occurrence) =>
        occurrence is StaticOccurrence.ExactlyOne or StaticOccurrence.OneOrMore ? 1 : 0;

    /// <summary>Gets the maximum count: 0, 1, or 2 for "many".</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns>The largest count that the occurrence allows; any count above one is 2.</returns>
    internal static int Maximum(StaticOccurrence occurrence) =>
        occurrence switch
        {
            StaticOccurrence.Zero => 0,
            StaticOccurrence.ZeroOrOne or StaticOccurrence.ExactlyOne => 1,
            _ => Many,
        };

    /// <summary>Determines whether the occurrence allows no item.</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns><see langword="true"/> for <c>empty-sequence()</c>, <c>?</c>, and <c>*</c>.</returns>
    internal static bool AllowsEmpty(StaticOccurrence occurrence) => Minimum(occurrence) == 0;

    /// <summary>Determines whether the occurrence allows more than one item.</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns><see langword="true"/> for <c>*</c> and <c>+</c>.</returns>
    internal static bool AllowsMany(StaticOccurrence occurrence) => Maximum(occurrence) == Many;

    /// <summary>The occurrence of a concatenation: minima and maxima add.</summary>
    /// <param name="left">The occurrence of the first operand.</param>
    /// <param name="right">The occurrence of the second operand.</param>
    /// <returns>The occurrence of <c>(left, right)</c>.</returns>
    internal static StaticOccurrence Sequence(StaticOccurrence left, StaticOccurrence right) =>
        FromBounds(Minimum(left) + Minimum(right), Math.Min(Maximum(left) + Maximum(right), Many));

    /// <summary>The occurrence of a loop over a sequence whose body yields a sequence: minima and maxima multiply.</summary>
    /// <param name="outer">The occurrence of the sequence that the loop iterates.</param>
    /// <param name="inner">The occurrence of the result of one iteration.</param>
    /// <returns>The occurrence of the result of the loop.</returns>
    internal static StaticOccurrence Product(StaticOccurrence outer, StaticOccurrence inner) =>
        FromBounds(Minimum(outer) * Minimum(inner), Math.Min(Maximum(outer) * Maximum(inner), Many));

    /// <summary>The least occurrence that allows every count of both operands (the occurrence of a union of sequence types).</summary>
    /// <param name="left">The first occurrence.</param>
    /// <param name="right">The second occurrence.</param>
    /// <returns>The least upper bound.</returns>
    internal static StaticOccurrence Union(StaticOccurrence left, StaticOccurrence right) =>
        FromBounds(Math.Min(Minimum(left), Minimum(right)), Math.Max(Maximum(left), Maximum(right)));

    /// <summary>The greatest occurrence that both operands allow (the occurrence of an intersection of sequence types).</summary>
    /// <param name="left">The first occurrence.</param>
    /// <param name="right">The second occurrence.</param>
    /// <returns>The greatest lower bound; two occurrences that share no count give <see cref="StaticOccurrence.Zero"/>, the empty type.</returns>
    internal static StaticOccurrence Intersect(StaticOccurrence left, StaticOccurrence right)
    {
        var minimum = Math.Max(Minimum(left), Minimum(right));
        var maximum = Math.Min(Maximum(left), Maximum(right));
        return minimum > maximum ? StaticOccurrence.Zero : FromBounds(minimum, maximum);
    }

    /// <summary>Determines whether every count that one occurrence allows is also allowed by the other.</summary>
    /// <param name="sub">The occurrence that must be contained.</param>
    /// <param name="super">The occurrence that must contain it.</param>
    /// <returns><see langword="true"/> when <paramref name="sub"/> is contained in <paramref name="super"/>.</returns>
    internal static bool IsSubtype(StaticOccurrence sub, StaticOccurrence super) =>
        Minimum(super) <= Minimum(sub) && Maximum(sub) <= Maximum(super);

    private static StaticOccurrence FromBounds(int minimum, int maximum) =>
        (minimum, maximum) switch
        {
            (_, 0) => StaticOccurrence.Zero,
            (0, 1) => StaticOccurrence.ZeroOrOne,
            (_, 1) => StaticOccurrence.ExactlyOne,
            (0, _) => StaticOccurrence.ZeroOrMore,
            _ => StaticOccurrence.OneOrMore,
        };
}
