namespace NetEvolve.Schemas.Xml.Text.Unicode;

using System;

/// <summary>
/// Embedded Unicode 3.1.0 general categories and block names, the Unicode version XSD 1.0 Part 2 (Appendix F) cites.
/// </summary>
/// <remarks>
/// The XSD pattern facet selects these tables in XSD 1.0 mode and <see cref="UnicodeTables"/> in XSD 1.1 mode. Only the runs
/// and the block names the regex parser needs are kept: XSD patterns have no case folding. The block names are exactly the
/// <c>Blocks-3.1.txt</c> names, without alias rows; a name with several ranges (<c>PrivateUse</c>, <c>Specials</c>) chains them.
/// </remarks>
internal static partial class UnicodeTables31
{
    /// <summary>The Unicode Character Database version of these tables.</summary>
    internal const string Version = "3.1.0";

    private const int MaxCodePoint = 0x10FFFF;

    /// <summary>Gets the number of general category runs; consecutive runs may share a category.</summary>
    internal static int CategoryRunCount => CategoryStarts.Length;

    /// <summary>Returns one general category run.</summary>
    /// <param name="index">The run, 0 to <see cref="CategoryRunCount"/> minus one.</param>
    /// <param name="first">The first code point of the run.</param>
    /// <param name="last">The last code point of the run.</param>
    /// <returns>The category of the run; code points Unicode 3.1 did not assign are <see cref="UnicodeGeneralCategory.Cn"/>.</returns>
    internal static UnicodeGeneralCategory GetCategoryRun(int index, out int first, out int last)
    {
        first = CategoryStarts[index];
        last = index + 1 < CategoryStarts.Length ? CategoryStarts[index + 1] - 1 : MaxCodePoint;
        return (UnicodeGeneralCategory)CategoryValues[index];
    }

    /// <summary>Finds a block by its normalized name (spaces and underscores removed, hyphens and case kept).</summary>
    /// <param name="normalizedName">The normalized name.</param>
    /// <returns>A handle for <see cref="GetBlockRange(int, out int, out int)"/>, or <see cref="UnicodeTables.NoBlock"/>.</returns>
    internal static int FindBlock(ReadOnlySpan<char> normalizedName) => UnicodeTables.FindKey(NameKeys, normalizedName);

    /// <summary>Returns one range of a block name handle; a name with several ranges chains them through the returned next row.</summary>
    /// <param name="row">The handle of <see cref="FindBlock(ReadOnlySpan{char})"/>, then each returned next row.</param>
    /// <param name="first">The first code point of the range.</param>
    /// <param name="last">The last code point of the range.</param>
    /// <returns>The row of the next range; check it with <see cref="IsBlockRow(int)"/>.</returns>
    internal static int GetBlockRange(int row, out int first, out int last)
    {
        first = NameFirst[row];
        last = NameLast[row];
        return NameNext[row];
    }

    /// <summary>Tests whether a row of <see cref="GetBlockRange(int, out int, out int)"/> exists.</summary>
    /// <param name="row">The row.</param>
    /// <returns><see langword="true"/> when the row is valid.</returns>
    internal static bool IsBlockRow(int row) => (uint)row < (uint)NameFirst.Length;
}
