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

        if (!_entries.ContainsKey(character))
        {
            _order.Add(character);
        }

        _entries[character] = replacement;
    }

    // ponytail: the placeholders are private-use characters, so a private-use character of the content would be restored wrongly;
    // the first 6400 entries are masked. Upgrade to a writer with a raw-text event when that matters.
    private const char FirstPlaceholder = '';
    private const int MaxPlaceholders = 0xF8FF - 0xE000 + 1;
    private readonly List<string> _order = [];

    /// <summary>Replaces each mapped character of a value with a placeholder that <see cref="Restore"/> expands.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The masked value.</returns>
    public string Mask(string value)
    {
        var output = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var width =
                char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) ? 2 : 1;
            var index = _order.IndexOf(value.Substring(i, width));
            _ = index is >= 0 and < MaxPlaceholders
                ? output.Append((char)(FirstPlaceholder + index))
                : output.Append(value, i, width);
            i += width - 1;
        }

        return output.ToString();
    }

    /// <summary>Replaces the placeholders of <see cref="Mask"/> with the replacement strings.</summary>
    /// <param name="markup">The written markup.</param>
    /// <returns>The markup with the replacements.</returns>
    public string Restore(string markup)
    {
        var output = new StringBuilder(markup.Length);
        foreach (var c in markup)
        {
            var index = c - FirstPlaceholder;
            _ =
                index >= 0 && index < _order.Count && index < MaxPlaceholders
                    ? output.Append(_entries[_order[index]])
                    : output.Append(c);
        }

        return output.ToString();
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
