namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Generic;

/// <summary>
/// The script reordering of the <c>reorder</c> parameter (UTS #35, Part 5): the listed script groups move before all other scripts, in the
/// order of the list; space, punctuation, symbols, currency symbols, and digits stay where they are, and the scripts that are not listed
/// follow in the order of the table.
/// </summary>
/// <remarks>
/// A group is a range of primary weights of the embedded table: the primary weights of the letters (general category L) of the script, from
/// UnicodeData.txt and Scripts.txt 18.0.0 and the table. Only scripts whose range is closed in the table are supported (see
/// <see cref="Supported"/>); every other code is refused, never approximated. The weights of a reordered primary level carry the rank of
/// their group in the bits above the 16 bits of the weight, so the order of the weights is the order of the ranks first, and the order of
/// the table inside a rank.
/// </remarks>
internal sealed class UcaReorder
{
    // The scripts in the order of the table, with the first and last primary weight of their letters.
    private static readonly (string Code, int First, int Last)[] Groups =
    [
        ("Latn", 0x2485, 0x2861),
        ("Grek", 0x2865, 0x2891),
        ("Cyrl", 0x28CE, 0x2A8E),
        ("Geor", 0x2AE8, 0x2B3D),
        ("Armn", 0x2B3E, 0x2B66),
        ("Hebr", 0x2B67, 0x2B7C),
        ("Arab", 0x2BAD, 0x2C9D),
    ];

    private const int RankShift = 16;

    // The rank of a group in the order of the list, one for every group that is not in the list.
    private readonly int[] _rank;
    private readonly int _otherRank;

    private UcaReorder(int[] rank, int otherRank)
    {
        _rank = rank;
        _otherRank = otherRank;
    }

    /// <summary>Gets the codes of the supported scripts, in the order of the table.</summary>
    public static IReadOnlyList<string> Supported { get; } = Array.ConvertAll(Groups, group => group.Code);

    /// <summary>Parses the value of the <c>reorder</c> parameter.</summary>
    /// <param name="value">A comma-separated list of script codes (four letters, in any case).</param>
    /// <param name="reorder">The reordering.</param>
    /// <returns><see langword="false"/> for an empty list or item, a repeated code, and a code that is not supported.</returns>
    public static bool TryParse(ReadOnlySpan<char> value, out UcaReorder? reorder)
    {
        reorder = null;
        var rank = new int[Groups.Length];
        var count = 0;
        while (true)
        {
            var comma = value.IndexOf(',');
            var item = comma < 0 ? value : value.Slice(0, comma);
            var index = IndexOf(item);
            if (index < 0 || rank[index] != 0)
            {
                return false;
            }

            rank[index] = ++count;
            if (comma < 0)
            {
                break;
            }

            value = value.Slice(comma + 1);
        }

        reorder = new UcaReorder(rank, count + 1);
        return true;
    }

    /// <summary>Gets the weight a primary weight has after the reordering.</summary>
    /// <param name="primary">The primary weight of the table.</param>
    /// <returns>The primary weight to compare.</returns>
    public int Map(int primary)
    {
        if (primary < Groups[0].First)
        {
            return primary;
        }

        var rank = _otherRank;
        for (var i = 0; i < Groups.Length; i++)
        {
            if (primary >= Groups[i].First && primary <= Groups[i].Last)
            {
                if (_rank[i] != 0)
                {
                    rank = _rank[i];
                }

                break;
            }
        }

        return (rank << RankShift) | primary;
    }

    private static int IndexOf(ReadOnlySpan<char> code)
    {
        for (var i = 0; i < Groups.Length; i++)
        {
            if (code.Equals(Groups[i].Code.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
