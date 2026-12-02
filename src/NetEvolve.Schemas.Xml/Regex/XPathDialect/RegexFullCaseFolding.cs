namespace NetEvolve.Schemas.Xml.Regex.XPathDialect;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Text.Unicode;

/// <summary>
/// The full case folding for the option <see cref="RegexOptions.FullCaseFolding"/>: the multi-code-point folds of the
/// <c>F</c> entries of <c>CaseFolding.txt</c> and the code points that share them, built from the embedded tables.
/// </summary>
internal static class RegexFullCaseFolding
{
    private static readonly Dictionary<long, int[]> Classes = Build();

    /// <summary>Appends the full case folding of a code point: its <c>F</c> entry, else its simple folding.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <param name="folded">The list that receives the folded code points.</param>
    internal static void AppendFold(int codePoint, List<int> folded)
    {
        Span<int> buffer = stackalloc int[UnicodeTables.MaxFullFoldLength];
        var length = UnicodeTables.FullCaseFold(codePoint, buffer);
        if (length == 0)
        {
            folded.Add(UnicodeTables.SimpleCaseFold(codePoint));
            return;
        }

        for (var i = 0; i < length; i++)
        {
            folded.Add(buffer[i]);
        }
    }

    /// <summary>Tests whether a folded sequence is the full folding of some code point.</summary>
    /// <param name="folded">Two or three folded code points.</param>
    /// <returns><see langword="true"/> when at least one code point folds to the sequence.</returns>
    internal static bool IsFold(ReadOnlySpan<int> folded) => Classes.ContainsKey(Pack(folded));

    /// <summary>Gets the code points whose full folding is a folded sequence of two or three code points.</summary>
    /// <param name="folded">The folded sequence; must satisfy <see cref="IsFold"/>.</param>
    /// <returns>The code points as sorted range pairs.</returns>
    internal static int[] MultiClass(ReadOnlySpan<int> folded)
    {
        var builder = new RegexSetMath.Builder();
        foreach (var codePoint in Classes[Pack(folded)])
        {
            builder.Add(codePoint, codePoint);
        }

        return builder.Build();
    }

    /// <summary>Gets the code points whose full folding is one folded code point.</summary>
    /// <param name="folded">The folded code point.</param>
    /// <returns>The code points as sorted range pairs: the case variants, without those that fold to several code points.</returns>
    internal static int[] SingleClass(int folded)
    {
        var builder = new RegexSetMath.Builder();
        if (!RegexCaseVariants.TryGetVariants(folded, out var variants))
        {
            builder.Add(folded, folded);
            return builder.Build();
        }

        Span<int> buffer = stackalloc int[UnicodeTables.MaxFullFoldLength];
        for (var i = 0; i < variants.Length; i++)
        {
            if (UnicodeTables.FullCaseFold(variants[i], buffer) == 0)
            {
                builder.Add(variants[i], variants[i]);
            }
        }

        return builder.Build();
    }

    // Three code points of 21 bits fit into a long; a code point is never 0 in a folding.
    private static long Pack(ReadOnlySpan<int> folded)
    {
        long key = 0;
        for (var i = 0; i < folded.Length; i++)
        {
            key = (key << 21) | (uint)folded[i];
        }

        return key;
    }

    private static Dictionary<long, int[]> Build()
    {
        var lists = new Dictionary<long, List<int>>();
        var buffer = new int[UnicodeTables.MaxFullFoldLength];
        for (var i = 0; i < UnicodeTables.FullCaseFoldCount; i++)
        {
            var length = UnicodeTables.FullCaseFoldAt(i, buffer);
            var key = Pack(buffer.AsSpan(0, length));
            if (!lists.TryGetValue(key, out var list))
            {
                list = [];
                lists.Add(key, list);
            }

            list.Add(UnicodeTables.FullCaseFoldKey(i));
        }

        var classes = new Dictionary<long, int[]>(lists.Count);
        foreach (var pair in lists)
        {
            classes.Add(pair.Key, [.. pair.Value]);
        }

        return classes;
    }
}
