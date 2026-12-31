namespace NetEvolve.Schemas.Xml.Text.Unicode;

using System;
using System.Collections.Generic;

/// <summary>The Script property (<c>Scripts.txt</c>, names from <c>PropertyValueAliases.txt</c>) of the pinned Unicode version.</summary>
internal static partial class UnicodeTables
{
    /// <summary>The value that <see cref="FindScript(ReadOnlySpan{char})"/> returns for a name that no script has.</summary>
    internal const int NoScript = -1;

    /// <summary>Returns the script of a code point as its position among the <c>sc</c> values of <c>PropertyValueAliases.txt</c>.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The script ordinal for <see cref="GetScriptName(int)"/>; a code point that <c>Scripts.txt</c> does not list, and any value outside U+0000 to U+10FFFF, is <c>Unknown</c>.</returns>
    internal static int GetScript(int codePoint) =>
        (uint)codePoint > MaxCodePoint ? UnknownScript() : ScriptValues[FloorIndex(ScriptStarts, codePoint)];

    /// <summary>Returns the long name of a script, such as <c>Old_Italic</c>.</summary>
    /// <param name="script">A value returned by <see cref="GetScript(int)"/> or <see cref="FindScript(ReadOnlySpan{char})"/>.</param>
    /// <returns>The long name, or <c>Unknown</c> for any other value.</returns>
    internal static string GetScriptName(int script) =>
        (uint)script < (uint)ScriptNames.Length ? ScriptNames[script] : ScriptNames[UnknownScript()];

    /// <summary>Finds a script by one of its names: the long name, the short name, or another alias of <c>PropertyValueAliases.txt</c>.</summary>
    /// <param name="name">The name; the match is exact, so case, underscores, and spaces count.</param>
    /// <returns>The script ordinal, or <see cref="NoScript"/> when no script has this name.</returns>
    internal static int FindScript(ReadOnlySpan<char> name)
    {
        var row = FindKey(ScriptKeys, name);
        return row < 0 ? NoScript : ScriptKeyValues[row];
    }

    /// <summary>Returns the code points of a script as ranges.</summary>
    /// <param name="script">A value returned by <see cref="FindScript(ReadOnlySpan{char})"/>.</param>
    /// <returns>Pairs of the first and the last code point of each range, in ascending order; empty for a script without code points, such as <c>Katakana_Or_Hiragana</c>.</returns>
    internal static int[] ScriptRanges(int script)
    {
        var ranges = new List<int>();
        for (var run = 0; run < ScriptStarts.Length; run++)
        {
            if (ScriptValues[run] != script)
            {
                continue;
            }

            ranges.Add(ScriptStarts[run]);
            ranges.Add(run + 1 < ScriptStarts.Length ? ScriptStarts[run + 1] - 1 : MaxCodePoint);
        }

        return ranges.ToArray();
    }

    // The ordinal of Unknown (Zzzz); a method, not a field, because the order of the static initializers of the generated file is not defined.
    private static int UnknownScript() => Array.IndexOf(ScriptNames, "Unknown");
}
