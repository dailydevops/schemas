namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;

/// <summary>A set of characters: ranges, general categories, or the complement of both. The ranges are sorted and merged once, so a match costs a binary search however large the set is.</summary>
internal sealed class IxmlTerminal
{
    private readonly bool _isExclusion;
    private readonly int[] _ranges;
    private readonly uint _categories;

    /// <summary>Initializes a new instance of the <see cref="IxmlTerminal"/> class.</summary>
    /// <param name="isExclusion"><see langword="true"/> for the complement of the set.</param>
    /// <param name="ranges">Pairs of first and last code point, in any order.</param>
    /// <param name="categories">The mask of the general categories that belong to the set.</param>
    internal IxmlTerminal(bool isExclusion, int[] ranges, uint categories)
    {
        _isExclusion = isExclusion;
        _categories = categories;
        _ranges = Merge(ranges);
    }

    /// <summary>Determines whether a code point is in the set.</summary>
    internal bool Matches(int point)
    {
        var inside = false;
        var low = 0;
        var high = (_ranges.Length / 2) - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (point < _ranges[middle * 2])
            {
                high = middle - 1;
            }
            else if (point > _ranges[(middle * 2) + 1])
            {
                low = middle + 1;
            }
            else
            {
                inside = true;
                break;
            }
        }

        if (!inside && _categories != 0)
        {
            inside = ((_categories >> (int)CodePoints.Category(point)) & 1) != 0;
        }

        return inside != _isExclusion;
    }

    private static int[] Merge(int[] ranges)
    {
        var keys = new long[ranges.Length / 2];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = ((long)ranges[i * 2] << 32) | (uint)ranges[(i * 2) + 1];
        }

        Array.Sort(keys);
        var merged = new int[keys.Length * 2];
        var count = 0;
        foreach (var key in keys)
        {
            var from = (int)(key >> 32);
            var to = (int)(key & 0xFFFFFFFF);
            if (count > 0 && from <= merged[count - 1] + 1)
            {
                if (to > merged[count - 1])
                {
                    merged[count - 1] = to;
                }
            }
            else
            {
                merged[count++] = from;
                merged[count++] = to;
            }
        }

        Array.Resize(ref merged, count);
        return merged;
    }
}
