namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using System.Text;

/// <summary>The character map of the <c>use-character-maps</c> parameter (Serialization 3.1, 11): one character and its replacement string.</summary>
internal sealed class CharacterMap
{
    private readonly Dictionary<string, string> _entries = new(StringComparer.Ordinal);

    /// <summary>Adds an entry.</summary>
    /// <param name="character">The character, one Unicode code point (a surrogate pair counts as one).</param>
    /// <param name="replacement">The replacement string.</param>
    /// <exception cref="Errors.XPathException">The key is not one character (SEPM0016).</exception>
    public void Add(string character, string replacement)
    {
        var single =
            character.Length == 1
            || (character.Length == 2 && char.IsHighSurrogate(character[0]) && char.IsLowSurrogate(character[1]));
        if (!single)
        {
            throw SerializeErrors.InvalidParameter();
        }

        _entries[character] = replacement;
    }

    /// <summary>Replaces the mapped characters of a value; a replacement is output as is, the other text goes through <paramref name="escape"/>.</summary>
    /// <param name="value">The value.</param>
    /// <param name="escape">Escapes a stretch of unmapped text.</param>
    /// <returns>The text.</returns>
    public string Apply(string value, Func<string, string> escape)
    {
        var output = new StringBuilder(value.Length);
        var start = 0;
        var i = 0;
        while (i < value.Length)
        {
            var width =
                char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) ? 2 : 1;
            if (_entries.TryGetValue(value.Substring(i, width), out var replacement))
            {
                _ = output.Append(escape(value.Substring(start, i - start))).Append(replacement);
                start = i + width;
            }

            i += width;
        }

        return output.Append(escape(value.Substring(start))).ToString();
    }
}
