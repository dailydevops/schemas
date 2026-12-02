namespace NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;

using System;
using System.Collections.Generic;
using System.Diagnostics;

/// <summary>
/// An immutable set of the tokens of an enumeration or notation list that answers membership for a span without
/// allocating, so the check of an attribute value does not scan the declared tokens.
/// </summary>
/// <remarks>Open addressing over a power-of-two table; the hash is FNV-1a with a seed taken once per set, so the
/// collisions of one document cannot be planned against the table of another process.</remarks>
internal sealed class DtdTokenSet
{
    private readonly string?[] _slots;
    private readonly int _mask;
    private readonly uint _seed;

    private DtdTokenSet(IReadOnlyList<string> tokens)
    {
        var capacity = 4;
        while (capacity < tokens.Count * 2)
        {
            capacity <<= 1;
        }

        _slots = new string?[capacity];
        _mask = capacity - 1;
        _seed = unchecked((uint)Stopwatch.GetTimestamp() * 2654435761u) ^ 2166136261u;
        for (var i = 0; i < tokens.Count; i++)
        {
            Add(tokens[i]);
        }
    }

    /// <summary>Creates the set of the declared values.</summary>
    /// <param name="values">The declared tokens or notation names.</param>
    /// <returns>The set.</returns>
    internal static DtdTokenSet Create(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        return new DtdTokenSet(values);
    }

    /// <summary>Tests whether a value is one of the tokens, by ordinal comparison.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the value is declared.</returns>
    internal bool Contains(ReadOnlySpan<char> value)
    {
        var slot = (int)(Hash(value, _seed) & (uint)_mask);
        while (_slots[slot] is { } candidate)
        {
            if (value.SequenceEqual(candidate.AsSpan()))
            {
                return true;
            }

            slot = (slot + 1) & _mask;
        }

        return false;
    }

    private void Add(string token)
    {
        var slot = (int)(Hash(token.AsSpan(), _seed) & (uint)_mask);
        while (_slots[slot] is { } existing)
        {
            if (string.Equals(existing, token, StringComparison.Ordinal))
            {
                return;
            }

            slot = (slot + 1) & _mask;
        }

        _slots[slot] = token;
    }

    private static uint Hash(ReadOnlySpan<char> text, uint seed)
    {
        var hash = seed;
        for (var i = 0; i < text.Length; i++)
        {
            hash = unchecked((hash ^ text[i]) * 16777619u);
        }

        // Spread the low bits, which FNV leaves weak for the last characters.
        hash ^= hash >> 15;

        return unchecked(hash * 2246822519u) ^ (hash >> 13);
    }
}
