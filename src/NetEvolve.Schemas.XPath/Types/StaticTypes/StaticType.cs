namespace NetEvolve.Schemas.XPath.Types.StaticTypes;

using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// A static sequence type (XPath 3.1, 2.5.5; Formal Semantics, 3.3): a choice of item types and an occurrence. <c>empty-sequence()</c> has
/// no item type and the occurrence <see cref="StaticOccurrence.Zero"/>. Immutable; two sequence types with the same alternatives and
/// occurrence are equal, in any order of the alternatives.
/// </summary>
/// <remarks>
/// <para>
/// The alternatives are normalized: an alternative that is a subtype of another one is dropped. A union (or a concatenation) that would
/// hold more than <see cref="MaxUnionAlternatives"/> alternatives falls back to <c>item()*</c>, the pessimistic type, so the cost of the
/// inference stays bounded.
/// </para>
/// <para>
/// Limitation: the occurrence is one of five values, so a type does not tell exactly how many items a sequence holds above one.
/// </para>
/// </remarks>
internal sealed class StaticType : IEquatable<StaticType>
{
    /// <summary>The most alternatives that a union of sequence types keeps; a larger union is <c>item()*</c>.</summary>
    internal const int MaxUnionAlternatives = 16;

    private readonly StaticItemType[] _alternatives;

    private StaticType(StaticItemType[] alternatives, StaticOccurrence occurrence)
    {
        _alternatives = alternatives;
        Quantifier = occurrence;
    }

    /// <summary>Gets <c>empty-sequence()</c>.</summary>
    public static StaticType Empty { get; } = new([], StaticOccurrence.Zero);

    /// <summary>Gets <c>item()*</c>: the type of a value that nothing is known about.</summary>
    public static StaticType AnyItems { get; } = new([StaticItemType.Item], StaticOccurrence.ZeroOrMore);

    /// <summary>Gets the alternative item types; empty for <c>empty-sequence()</c>.</summary>
    public IReadOnlyList<StaticItemType> Alternatives => _alternatives;

    /// <summary>Gets the occurrence (<c>quantifier</c> of the Formal Semantics).</summary>
    public StaticOccurrence Quantifier { get; }

    /// <summary>Creates a sequence type of one item type.</summary>
    /// <param name="item">The item type.</param>
    /// <param name="occurrence">The occurrence; <see cref="StaticOccurrence.Zero"/> gives <see cref="Empty"/>.</param>
    /// <returns>The sequence type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public static StaticType Of(StaticItemType item, StaticOccurrence occurrence)
    {
        ArgumentNullException.ThrowIfNull(item);

        return occurrence == StaticOccurrence.Zero ? Empty : new([item], occurrence);
    }

    /// <summary>Gets the type of one item of this type (<c>prime</c> of the Formal Semantics).</summary>
    /// <returns>The same alternatives with the occurrence exactly one; <c>empty-sequence()</c> for <c>empty-sequence()</c>, which has no item.</returns>
    public StaticType Prime() => _alternatives.Length == 0 ? Empty : new(_alternatives, StaticOccurrence.ExactlyOne);

    /// <summary>Gets the same item types with another occurrence.</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns>The sequence type; <c>empty-sequence()</c> when this type has no item type or <paramref name="occurrence"/> is <see cref="StaticOccurrence.Zero"/>.</returns>
    public StaticType Quantify(StaticOccurrence occurrence) =>
        _alternatives.Length == 0 || occurrence == StaticOccurrence.Zero ? Empty : new(_alternatives, occurrence);

    /// <summary>Gets the sequence type of a value that has this type or the other (the union of sequence types).</summary>
    /// <param name="other">The other type.</param>
    /// <returns>The union: the alternatives of both and the least occurrence that allows both; <see cref="AnyItems"/> above the size cap.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public StaticType Union(StaticType other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Create(
            [.. _alternatives, .. other._alternatives],
            StaticOccurrences.Union(Quantifier, other.Quantifier)
        );
    }

    /// <summary>Gets the sequence type of the concatenation <c>(this, other)</c>.</summary>
    /// <param name="other">The type of the second operand.</param>
    /// <returns>The alternatives of both and the sum of the occurrences; <see cref="AnyItems"/> above the size cap.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public StaticType Concat(StaticType other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Create(
            [.. _alternatives, .. other._alternatives],
            StaticOccurrences.Sequence(Quantifier, other.Quantifier)
        );
    }

    /// <summary>Gets the sequence type of a value that has this type and the other (the intersection of sequence types).</summary>
    /// <param name="other">The other type.</param>
    /// <returns>
    /// The item types that both allow and the greatest occurrence that both allow; <see cref="Empty"/> when nothing is left. Where the overlap of
    /// two item types is not decided (incomparable function, map, or array types) the item type of this type is kept.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public StaticType Intersect(StaticType other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var common = new List<StaticItemType>();
        foreach (var left in _alternatives)
        {
            foreach (var right in other._alternatives)
            {
                if (left.IntersectWith(right) is { } item)
                {
                    common.Add(item);
                }
            }
        }

        return Create([.. common], StaticOccurrences.Intersect(Quantifier, other.Quantifier));
    }

    /// <summary>Determines whether every value of this type is also a value of another type (the subtype relation <c>&lt;:</c>).</summary>
    /// <param name="other">The other type.</param>
    /// <returns><see langword="true"/> when this type is a subtype of <paramref name="other"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOf(StaticType other) => IsContainedIn(other, promote: false);

    /// <summary>Determines whether a value of this type is accepted where another type is expected: a subtype, or an atomic type that promotes (numeric promotion, <c>xs:anyURI</c> to <c>xs:string</c>).</summary>
    /// <param name="other">The expected type.</param>
    /// <returns><see langword="true"/> when this type is a subtype of <paramref name="other"/> after the promotion of its atomic items.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOrPromotable(StaticType other) => IsContainedIn(other, promote: true);

    /// <inheritdoc />
    public bool Equals(StaticType? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || Quantifier != other.Quantifier || _alternatives.Length != other._alternatives.Length)
        {
            return false;
        }

        foreach (var alternative in _alternatives)
        {
            if (Array.IndexOf(other._alternatives, alternative) < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is StaticType other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        // The alternatives are a set, so their hash codes are combined without regard to the order.
        var sum = 0;
        foreach (var alternative in _alternatives)
        {
            sum += alternative.GetHashCode();
        }
        unchecked
        {
            return (((int)Quantifier * 397) ^ sum) * 397 ^ _alternatives.Length;
        }
    }

    /// <summary>Writes the type in the syntax of an XPath sequence type; a choice of item types is written <c>(a|b)</c>, which is not XPath syntax.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        if (_alternatives.Length == 0)
        {
            return "empty-sequence()";
        }

        var text = new StringBuilder();
        if (_alternatives.Length == 1)
        {
            _ = text.Append(_alternatives[0]);
        }
        else
        {
            _ = text.Append('(');
            for (var i = 0; i < _alternatives.Length; i++)
            {
                _ = text.Append(i == 0 ? string.Empty : "|").Append(_alternatives[i]);
            }

            _ = text.Append(')');
        }

        return text.Append(
                Quantifier switch
                {
                    StaticOccurrence.ZeroOrOne => "?",
                    StaticOccurrence.ZeroOrMore => "*",
                    StaticOccurrence.OneOrMore => "+",
                    _ => string.Empty,
                }
            )
            .ToString();
    }

    private bool IsContainedIn(StaticType other, bool promote)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (!StaticOccurrences.IsSubtype(Quantifier, other.Quantifier))
        {
            return false;
        }

        foreach (var alternative in _alternatives)
        {
            var covered = false;
            foreach (var candidate in other._alternatives)
            {
                if (promote ? alternative.IsSubtypeOrPromotable(candidate) : alternative.IsSubtypeOf(candidate))
                {
                    covered = true;
                    break;
                }
            }

            if (!covered)
            {
                return false;
            }
        }

        return true;
    }

    // Drops an alternative that another one covers (the first of two equivalent ones stays), and falls back to item()* above the cap.
    private static StaticType Create(StaticItemType[] alternatives, StaticOccurrence occurrence)
    {
        if (occurrence == StaticOccurrence.Zero || alternatives.Length == 0)
        {
            return Empty;
        }

        var kept = new List<StaticItemType>(alternatives.Length);
        for (var i = 0; i < alternatives.Length; i++)
        {
            if (!IsCovered(alternatives, i))
            {
                kept.Add(alternatives[i]);
            }
        }

        return kept.Count > MaxUnionAlternatives ? AnyItems : new([.. kept], occurrence);
    }

    private static bool IsCovered(StaticItemType[] alternatives, int index)
    {
        for (var other = 0; other < alternatives.Length; other++)
        {
            if (other == index || !alternatives[index].IsSubtypeOf(alternatives[other]))
            {
                continue;
            }

            if (other < index || !alternatives[other].IsSubtypeOf(alternatives[index]))
            {
                return true;
            }
        }

        return false;
    }
}
