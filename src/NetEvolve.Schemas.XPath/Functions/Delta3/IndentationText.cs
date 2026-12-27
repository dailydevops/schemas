namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Text;

/// <summary>
/// The indentation of the serializers (Serialization 4.0, <c>indent-unit</c> and <c>indent-attributes</c>): the line break with the
/// indentation of a depth, and the layout of the attributes of an indented start tag.
/// </summary>
internal static class IndentationText
{
    private const string DefaultUnit = "  ";

    /// <summary>Builds a line feed followed by the indentation of a depth.</summary>
    /// <param name="unit">The string of one level; <see langword="null"/> for two spaces.</param>
    /// <param name="depth">The number of levels.</param>
    /// <returns>The text.</returns>
    public static string Create(string? unit, int depth)
    {
        var text = new StringBuilder("\n");
        for (var i = 0; i < depth; i++)
        {
            _ = text.Append(unit ?? DefaultUnit);
        }

        return text.ToString();
    }

    /// <summary>
    /// Puts every attribute and namespace declaration of a start tag on a line of its own when the tag begins a line: the line is
    /// indented one unit deeper than the tag, and the end of the tag follows the last attribute. A tag that follows other content
    /// on its line (mixed content) is left as it is.
    /// </summary>
    /// <param name="markup">The indented markup of the xml or xhtml method.</param>
    /// <param name="unit">The string of one level; <see langword="null"/> for two spaces.</param>
    /// <returns>The markup with the attributes on separate lines.</returns>
    public static string BreakAttributes(string markup, string? unit)
    {
        var step = unit ?? DefaultUnit;
        var result = new StringBuilder(markup.Length + 32);
        var i = 0;
        while (i < markup.Length)
        {
            var relative = System.MemoryExtensions.IndexOf(markup.AsSpan(i), '<');
            var open = relative < 0 ? -1 : i + relative;
            if (open < 0)
            {
                _ = result.Append(markup, i, markup.Length - i);
                break;
            }

            _ = result.Append(markup, i, open - i);
            i = open;
            if (Skip(markup, i, "<!--", "-->") is { } afterComment)
            {
                i = Copy(markup, result, i, afterComment);
            }
            else if (Skip(markup, i, "<![CDATA[", "]]>") is { } afterCdata)
            {
                i = Copy(markup, result, i, afterCdata);
            }
            else if (Skip(markup, i, "<?", "?>") is { } afterInstruction)
            {
                i = Copy(markup, result, i, afterInstruction);
            }
            else
            {
                i = WriteTag(markup, result, i, step);
            }
        }

        return result.ToString();
    }

    private static int? Skip(string markup, int start, string opening, string closing)
    {
        if (string.CompareOrdinal(markup, start, opening, 0, opening.Length) != 0)
        {
            return null;
        }

        var end = markup.IndexOf(closing, start + opening.Length, System.StringComparison.Ordinal);
        return end < 0 ? markup.Length : end + closing.Length;
    }

    private static int Copy(string markup, StringBuilder result, int start, int end)
    {
        _ = result.Append(markup, start, end - start);
        return end;
    }

    // A start or end tag, written from '<' to its '>'; the values are quoted with '"' and never hold a quote.
    private static int WriteTag(string markup, StringBuilder result, int start, string step)
    {
        var end = start + 1;
        var quoted = false;
        while (end < markup.Length && (quoted || markup[end] != '>'))
        {
            if (markup[end] == '"')
            {
                quoted = !quoted;
            }

            end++;
        }

        end = end < markup.Length ? end + 1 : markup.Length;
        var tag = markup.Substring(start, end - start);
        if (start + 1 < markup.Length && markup[start + 1] != '/' && BeginsLine(result, out var lineIndent))
        {
            tag = BreakTag(tag, lineIndent + step);
        }

        _ = result.Append(tag);
        return end;
    }

    // Whether the text written so far ends with a line feed (or is empty) and then only spaces and tabs; they are the indentation.
    private static bool BeginsLine(StringBuilder written, out string indentation)
    {
        var i = written.Length;
        while (i > 0 && (written[i - 1] == ' ' || written[i - 1] == '\t'))
        {
            i--;
        }

        indentation = written.ToString(i, written.Length - i);
        return i == 0 || written[i - 1] == '\n';
    }

    private static string BreakTag(string tag, string indentation)
    {
        var result = new StringBuilder(tag.Length + 16);
        var quoted = false;
        for (var i = 0; i < tag.Length; i++)
        {
            var c = tag[i];
            if (c == '"')
            {
                quoted = !quoted;
            }

            if (!quoted && c == ' ' && i + 1 < tag.Length && tag[i + 1] != '/' && tag[i + 1] != '>')
            {
                _ = result.Append('\n').Append(indentation);
            }
            else
            {
                _ = result.Append(c);
            }
        }

        return result.ToString();
    }
}
