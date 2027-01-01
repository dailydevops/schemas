namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// A string as substring matching reads it (Functions and Operators 3.1, 5.5): cut into segments of a starter and the combining marks that
/// follow it, with the weights of every level attributed to their segment. A match is a run of segments whose weights equal those of the
/// wanted value on every level, so it is equal in the collation, never splits a character, and, as the shortest such run, excludes the
/// ignorable characters around it. The weights are read over the whole string, so variable and numeric context is that of the string.
/// </summary>
internal sealed class UcaSearch
{
    // Per segment its start in the original string, followed by the length of the string.
    private readonly int[] _offsets;
    private readonly int[][] _weights;

    // Per level and segment the number of weights before the segment, followed by the number of all weights.
    private readonly int[][] _bounds;

    private UcaSearch(int[] offsets, int levels)
    {
        _offsets = offsets;
        _weights = new int[levels][];
        _bounds = new int[levels][];
    }

    private int Segments => _offsets.Length - 1;

    /// <summary>Gets whether the string has no weight on any level.</summary>
    public bool IsIgnorable => Array.TrueForAll(_weights, weights => weights.Length == 0);

    /// <summary>Reads a string.</summary>
    /// <param name="value">The string.</param>
    /// <param name="table">The table.</param>
    /// <param name="levels">The levels of the collation.</param>
    /// <param name="options">The parameters that change the weights.</param>
    /// <param name="normalization">Whether the weights are read from the canonical decomposition.</param>
    /// <param name="identical">Whether only the code points of the canonical decomposition count (identical strength).</param>
    /// <returns>The segmented weights.</returns>
    public static UcaSearch Create(
        string value,
        DucetTable table,
        UcaLevel[] levels,
        UcaOptions options,
        bool normalization,
        bool identical
    )
    {
        var offsets = new List<int>(value.Length + 1);
        var index = 0;
        while (index < value.Length)
        {
            var start = index;
            var codePoint = CanonicalDecomposition.ReadCodePoint(value, ref index);
            if (start == 0 || CanonicalDecomposition.IsStarter(codePoint))
            {
                offsets.Add(start);
            }
        }

        offsets.Add(value.Length);

        // The starts of the segments in the text that is read, which differ from the original ones after a decomposition.
        var text = value;
        var starts = offsets;
        if (normalization || identical)
        {
            var builder = new StringBuilder(value.Length);
            starts = new List<int>(offsets.Count);
            for (var i = 0; i + 1 < offsets.Count; i++)
            {
                starts.Add(builder.Length);
                _ = builder.Append(
                    CanonicalDecomposition.Decompose(value.Substring(offsets[i], offsets[i + 1] - offsets[i]))
                );
            }

            starts.Add(builder.Length);
            text = builder.ToString();
        }

        if (!identical)
        {
            (offsets, starts) = MergeContractions(table, text, offsets, starts);
        }

        var result = new UcaSearch([.. offsets], identical ? 1 : levels.Length);
        for (var level = 0; level < result._weights.Length; level++)
        {
            var weights = new List<int>(text.Length);
            var bounds = new int[offsets.Count];
            var segment = 0;
            if (identical)
            {
                var position = 0;
                while (position < text.Length)
                {
                    Advance(starts, position, weights.Count, bounds, ref segment);
                    weights.Add(CanonicalDecomposition.ReadCodePoint(text, ref position));
                }
            }
            else
            {
                var reader = new UcaLevelReader(text.AsSpan(), table, levels[level], options);
                while (reader.TryNext(out var weight))
                {
                    Advance(starts, reader.Source, weights.Count, bounds, ref segment);
                    weights.Add(weight);
                }
            }

            Advance(starts, text.Length, weights.Count, bounds, ref segment);
            result._weights[level] = [.. weights];
            result._bounds[level] = bounds;
        }

        return result;
    }

    // A contraction of several starters (a Thai prevowel and its consonant) has the weights of one unit, so its segments are one: the segments whose
    // start lies inside a contraction of the text that is read are dropped, from both lists of starts.
    private static (List<int> Offsets, List<int> Starts) MergeContractions(
        DucetTable table,
        string text,
        List<int> offsets,
        List<int> starts
    )
    {
        var drop = new bool[starts.Count];
        var any = false;
        var next = 1;
        var position = 0;
        while (position < text.Length)
        {
            var at = position;
            var codePoint = CanonicalDecomposition.ReadCodePoint(text, ref at);
            if (
                table.StartsContraction(codePoint)
                && table.TryMatchContiguous(text.AsSpan(), position, codePoint, out var length, out _, out _)
            )
            {
                at = position + length;
            }

            while (next < starts.Count - 1 && starts[next] < at)
            {
                if (starts[next] > position)
                {
                    drop[next] = true;
                    any = true;
                }

                next++;
            }

            position = at;
        }

        if (!any)
        {
            return (offsets, starts);
        }

        var keptOffsets = new List<int>(offsets.Count);
        var keptStarts = ReferenceEquals(offsets, starts) ? keptOffsets : new List<int>(starts.Count);
        for (var i = 0; i < starts.Count; i++)
        {
            if (drop[i])
            {
                continue;
            }

            keptOffsets.Add(offsets[i]);
            if (!ReferenceEquals(keptStarts, keptOffsets))
            {
                keptStarts.Add(starts[i]);
            }
        }

        return (keptOffsets, keptStarts);
    }

    // Closes every segment that ends at or before the source position of the next weight.
    private static void Advance(List<int> starts, int source, int count, int[] bounds, ref int segment)
    {
        while (segment + 1 < starts.Count && starts[segment + 1] <= source)
        {
            bounds[++segment] = count;
        }
    }

    /// <summary>Tells whether the string starts with a value that is not ignorable.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the first segment with a weight starts a match.</returns>
    public bool StartsWith(UcaSearch value)
    {
        var start = 0;
        while (start < Segments && IsEmpty(start))
        {
            start++;
        }

        return start < Segments && Matches(value, start, out _);
    }

    /// <summary>Tells whether the string ends with a value that is not ignorable.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when a match is followed by ignorable characters only.</returns>
    public bool EndsWith(UcaSearch value)
    {
        for (var start = Segments - 1; start >= 0; start--)
        {
            if (!IsEmpty(start) && Matches(value, start, out var end) && IsAtEnd(end))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds the first match of a value that is not ignorable.</summary>
    /// <param name="value">The value.</param>
    /// <param name="index">The index of the match in code units, <c>-1</c> when there is none.</param>
    /// <param name="length">The length of the match in code units.</param>
    /// <returns><see langword="true"/> when there is a match.</returns>
    // ponytail: compares at every segment, O(text * value); a KMP over the primary weights if long texts show up.
    public bool TryFind(UcaSearch value, out int index, out int length)
    {
        for (var start = 0; start < Segments; start++)
        {
            if (!IsEmpty(start) && Matches(value, start, out var end))
            {
                index = _offsets[start];
                length = _offsets[end] - index;
                return true;
            }
        }

        index = -1;
        length = 0;
        return false;
    }

    private bool IsEmpty(int segment)
    {
        foreach (var bounds in _bounds)
        {
            if (bounds[segment + 1] != bounds[segment])
            {
                return false;
            }
        }

        return true;
    }

    private bool IsAtEnd(int segment)
    {
        for (var level = 0; level < _bounds.Length; level++)
        {
            if (_bounds[level][segment] != _weights[level].Length)
            {
                return false;
            }
        }

        return true;
    }

    // The shortest run of segments from start that has as many weights as the value on every level, compared weight by weight.
    private bool Matches(UcaSearch value, int start, out int end)
    {
        end = start + 1;
        for (var level = 0; level < _bounds.Length; level++)
        {
            var bounds = _bounds[level];
            while (end < Segments && bounds[end] - bounds[start] < value._weights[level].Length)
            {
                end++;
            }
        }

        for (var level = 0; level < _bounds.Length; level++)
        {
            var bounds = _bounds[level];
            var run = _weights[level].AsSpan(bounds[start], bounds[end] - bounds[start]);
            if (!run.SequenceEqual(value._weights[level]))
            {
                return false;
            }
        }

        return true;
    }
}
