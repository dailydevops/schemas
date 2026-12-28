namespace NetEvolve.Schemas.Schematron.Patterns;

using System;

/// <summary>
/// Reads the item pattern forms of the XSLT 4.0 draft (section "Patterns", grammar <c>xpath-grammar.xml</c> of qtspecs at
/// <c>f0c99407</c>): <c>.</c>, <c>atomic(...)</c>, <c>map {...}</c> and <c>{...}</c>, <c>record(...)</c>, <c>array(...)</c>, and
/// <c>jnode(...)</c>, each with predicates. A node pattern is not read here: the XPath parser reads it, and this parser only
/// finds where it ends inside a map entry or an array.
/// </summary>
/// <remarks>
/// The scanner knows string literals, comments, and brackets, so that a predicate or a nested pattern never ends early. The text of
/// a predicate or of a nested node pattern is handed on as it is.
/// </remarks>
internal static class ItemPatternParser
{
    /// <summary>Determines whether the text at the offset starts an item pattern, and which one.</summary>
    /// <param name="text">The pattern text.</param>
    /// <param name="start">The offset to look at.</param>
    /// <param name="kind">The form.</param>
    /// <returns><see langword="true"/> when the text starts one of the forms; a name such as <c>map</c> alone is a node pattern.</returns>
    internal static bool TryClassify(string text, int start, out ItemPatternKind kind)
    {
        kind = default;
        var i = start;
        SkipTrivia(text, ref i);
        if (i >= text.Length)
        {
            return false;
        }

        if (text[i] == '{')
        {
            kind = ItemPatternKind.Map;
            return true;
        }

        if (text[i] == '.')
        {
            // A dot starts the context item pattern only when predicates, an occurrence indicator, or the end follow.
            var j = i + 1;
            SkipTrivia(text, ref j);
            if (j >= text.Length || text[j] is '[' or '?' or '*' or '+' or ',' or '}' or ')')
            {
                kind = ItemPatternKind.AnyItem;
                return true;
            }

            return false;
        }

        if (!char.IsLetter(text[i]))
        {
            return false;
        }

        var end = i;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '-' or '_'))
        {
            end++;
        }

        var word = text.AsSpan(i, end - i);
        var next = end;
        SkipTrivia(text, ref next);
        var opens = next < text.Length ? text[next] : '\0';
        if (word.SequenceEqual("map") && opens == '{')
        {
            kind = ItemPatternKind.Map;
            return true;
        }

        if (opens != '(' || (end < text.Length && text[end] == ':'))
        {
            return false;
        }

        if (word.SequenceEqual("atomic"))
        {
            kind = ItemPatternKind.Atomic;
        }
        else if (word.SequenceEqual("array"))
        {
            kind = ItemPatternKind.Array;
        }
        else if (word.SequenceEqual("record"))
        {
            kind = ItemPatternKind.Record;
        }
        else if (word.SequenceEqual("jnode"))
        {
            kind = ItemPatternKind.JNode;
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>Reads an item pattern and its predicates, starting at the offset.</summary>
    /// <param name="text">The pattern text.</param>
    /// <param name="start">The offset of the pattern.</param>
    /// <param name="syntax">The pattern.</param>
    /// <param name="message">The message of a syntax error.</param>
    /// <param name="errorOffset">The offset of a syntax error.</param>
    /// <returns><see langword="true"/> when the pattern is well formed.</returns>
    internal static bool TryParse(
        string text,
        int start,
        out ItemPatternSyntax syntax,
        out string message,
        out int errorOffset
    )
    {
        syntax = null!;
        message = string.Empty;
        errorOffset = start;
        if (!TryClassify(text, start, out var kind))
        {
            message = "The text is not an item pattern.";
            return false;
        }

        var i = start;
        SkipTrivia(text, ref i);
        var pattern = new ItemPatternSyntax { Kind = kind, Offset = i };
        var ok = kind switch
        {
            ItemPatternKind.AnyItem => ReadDot(ref i),
            ItemPatternKind.Map => ReadMap(text, ref i, pattern, out message, out errorOffset),
            ItemPatternKind.Atomic => ReadAtomic(text, ref i, pattern, out message, out errorOffset),
            ItemPatternKind.Array => ReadArray(text, ref i, pattern, out message, out errorOffset),
            ItemPatternKind.Record => ReadRecord(text, ref i, pattern, out message, out errorOffset),
            _ => ReadJNode(text, ref i, pattern, out message, out errorOffset),
        };
        if (!ok)
        {
            return false;
        }

        if (!ReadPredicates(text, ref i, pattern, out message, out errorOffset))
        {
            return false;
        }

        pattern.End = i;
        syntax = pattern;
        return true;
    }

    /// <summary>Reads a <c>SequencePattern</c> from the text of a map entry value or of an array.</summary>
    /// <param name="text">The whole pattern text.</param>
    /// <param name="start">The offset of the first character.</param>
    /// <param name="end">The offset after the last character.</param>
    /// <param name="sequence">The sequence pattern.</param>
    /// <param name="message">The message of a syntax error.</param>
    /// <param name="errorOffset">The offset of a syntax error.</param>
    /// <returns><see langword="true"/> when the text is a sequence pattern.</returns>
    internal static bool TryParseSequence(
        string text,
        int start,
        int end,
        out SequencePatternSyntax sequence,
        out string message,
        out int errorOffset
    )
    {
        sequence = null!;
        message = string.Empty;
        errorOffset = start;
        var first = start;
        var last = end;
        while (first < last && char.IsWhiteSpace(text[first]))
        {
            first++;
        }

        while (last > first && char.IsWhiteSpace(text[last - 1]))
        {
            last--;
        }

        if (first >= last)
        {
            message = "A sequence pattern is missing.";
            errorOffset = start;
            return false;
        }

        var slice = text.AsSpan(first, last - first);
        if (IsEmptySequence(slice))
        {
            sequence = new SequencePatternSyntax { IsEmpty = true };
            return true;
        }

        if (!TryClassify(text, first, out _))
        {
            sequence = new SequencePatternSyntax
            {
                Pattern = new PatternSegment(text.Substring(first, last - first), first),
            };
            return true;
        }

        // An item pattern is read structurally, so what follows its predicates is the occurrence indicator.
        var bounded = text.Substring(0, last);
        if (!TryParse(bounded, first, out var item, out message, out errorOffset))
        {
            return false;
        }

        var rest = item.End;
        SkipTrivia(bounded, ref rest);
        var occurrence = '\0';
        if (rest < last)
        {
            if (bounded[rest] is not ('?' or '*' or '+'))
            {
                message =
                    "An item pattern in a sequence pattern can only be followed by an occurrence indicator (?, *, or +).";
                errorOffset = rest;
                return false;
            }

            occurrence = bounded[rest];
            rest++;
            SkipTrivia(bounded, ref rest);
            if (rest < last)
            {
                message = "Unexpected text after the occurrence indicator of a sequence pattern.";
                errorOffset = rest;
                return false;
            }
        }

        sequence = new SequencePatternSyntax
        {
            Pattern = new PatternSegment(text.Substring(first, item.End - first), first),
            Occurrence = occurrence,
            IsSplit = true,
        };
        return true;
    }

    private static bool IsEmptySequence(ReadOnlySpan<char> slice)
    {
        const string Keyword = "empty-sequence";
        if (!slice.StartsWith(Keyword, StringComparison.Ordinal))
        {
            return false;
        }

        var rest = slice.Slice(Keyword.Length).Trim();
        if (rest.Length < 2 || rest[0] != '(' || rest[rest.Length - 1] != ')')
        {
            return false;
        }

        return rest.Slice(1, rest.Length - 2).Trim().IsEmpty;
    }

    private static bool ReadDot(ref int i)
    {
        i++;
        return true;
    }

    private static bool ReadPredicates(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        errorOffset = i;
        while (true)
        {
            var j = i;
            SkipTrivia(text, ref j);
            if (j >= text.Length || text[j] != '[')
            {
                return true;
            }

            var close = FindClosing(text, j);
            if (close < 0)
            {
                message = "A predicate of an item pattern is not closed.";
                errorOffset = j;
                return false;
            }

            pattern.Predicates.Add(new PatternSegment(text.Substring(j + 1, close - j - 1), j + 1));
            i = close + 1;
        }
    }

    private static bool ReadAtomic(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        i += "atomic".Length;
        SkipTrivia(text, ref i);
        errorOffset = i;
        var close = FindClosing(text, i);
        if (close < 0)
        {
            message = "The atomic pattern is not closed.";
            return false;
        }

        // EQName ("|" EQName)*: a type name only, no sequence type, no occurrence indicator, no function or map type.
        var at = i + 1;
        while (true)
        {
            SkipTrivia(text, ref at);
            var start = at;
            if (at >= close || !ReadEqName(text, ref at, close))
            {
                message = "The atomic pattern lists type names, separated by |.";
                errorOffset = start;
                return false;
            }

            pattern.Types.Add(new PatternSegment(text.Substring(start, at - start), start));
            SkipTrivia(text, ref at);
            if (at == close)
            {
                i = close + 1;
                return true;
            }

            if (text[at] != '|')
            {
                message =
                    "The atomic pattern lists type names, separated by |; a type name is not followed by anything else.";
                errorOffset = at;
                return false;
            }

            at++;
        }
    }

    private static bool ReadRecord(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        i += "record".Length;
        SkipTrivia(text, ref i);
        errorOffset = i;
        var close = FindClosing(text, i);
        if (close < 0)
        {
            message = "The record pattern is not closed.";
            return false;
        }

        pattern.Name = text.Substring(i + 1, close - i - 1).Trim();
        i = close + 1;
        return true;
    }

    // jnode(S, P): S is * or a constant, P is a sequence pattern (draft, "JNode Patterns").
    private static bool ReadJNode(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        i += "jnode".Length;
        SkipTrivia(text, ref i);
        errorOffset = i;
        var close = i < text.Length && text[i] == '(' ? FindClosing(text, i) : -1;
        if (close < 0)
        {
            message = "The jnode pattern is not closed.";
            return false;
        }

        i++;
        SkipTrivia(text, ref i);
        if (i < close && text[i] == '*')
        {
            pattern.Wildcard = true;
            i++;
        }
        else if (!ReadConstant(text, ref i, close, out var selector, out message, out errorOffset))
        {
            message =
                "The jnode pattern needs a selector as its first argument: *, a string, a number, a QName literal (#name), true(), or false().";

            return false;
        }
        else
        {
            pattern.Selector = selector;
        }

        SkipTrivia(text, ref i);
        if (i >= close || text[i] != ',')
        {
            message = "The jnode pattern needs a sequence pattern as its second argument.";
            errorOffset = i;
            return false;
        }

        if (!TryParseSequence(text, i + 1, close, out var member, out message, out errorOffset))
        {
            if (string.Equals(message, "A sequence pattern is missing.", StringComparison.Ordinal))
            {
                message = "The jnode pattern needs a sequence pattern as its second argument.";
            }

            return false;
        }

        pattern.Member = member;
        i = close + 1;
        return true;
    }

    private static bool ReadArray(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        i += "array".Length;
        SkipTrivia(text, ref i);
        errorOffset = i;
        var close = FindClosing(text, i);
        if (close < 0)
        {
            message = "The array pattern is not closed.";
            return false;
        }

        if (!TryParseSequence(text, i + 1, close, out var member, out message, out errorOffset))
        {
            if (string.Equals(message, "A sequence pattern is missing.", StringComparison.Ordinal))
            {
                message = "The array pattern needs a sequence pattern between the parentheses.";
            }

            return false;
        }

        pattern.Member = member;
        i = close + 1;
        return true;
    }

    private static bool ReadMap(
        string text,
        ref int i,
        ItemPatternSyntax pattern,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        if (text[i] != '{')
        {
            i += "map".Length;
            SkipTrivia(text, ref i);
        }

        errorOffset = i;
        var close = FindClosing(text, i);
        if (close < 0)
        {
            message = "The map pattern is not closed.";
            return false;
        }

        i++;
        SkipTrivia(text, ref i);
        if (i == close)
        {
            i = close + 1;
            return true;
        }

        if (text[i] == '*')
        {
            var after = i + 1;
            SkipTrivia(text, ref after);
            if (after == close)
            {
                pattern.Wildcard = true;
                i = close + 1;
                return true;
            }
        }

        while (true)
        {
            if (!ReadConstant(text, ref i, close, out var key, out message, out errorOffset))
            {
                return false;
            }

            SkipTrivia(text, ref i);
            SequencePatternSyntax? value = null;
            if (i < close && text[i] == ':')
            {
                i++;
                var end = EntryEnd(text, i, close);
                if (!TryParseSequence(text, i, end, out value, out message, out errorOffset))
                {
                    return false;
                }

                i = end;
            }

            pattern.Entries.Add(new MapEntrySyntax { Key = key, Value = value });
            SkipTrivia(text, ref i);
            if (i == close)
            {
                i = close + 1;
                return true;
            }

            if (text[i] != ',')
            {
                message = "A map pattern lists entries separated by commas.";
                errorOffset = i;
                return false;
            }

            i++;
            SkipTrivia(text, ref i);
            if (i < close && text[i] == '*')
            {
                var after = i + 1;
                SkipTrivia(text, ref after);
                if (after == close)
                {
                    pattern.Wildcard = true;
                    i = close + 1;
                    return true;
                }
            }
        }
    }

    // The value of an entry ends at the next comma outside of brackets, strings, and comments, or at the closing brace.
    private static int EntryEnd(string text, int from, int close)
    {
        var i = from;
        while (i < close)
        {
            var c = text[i];
            if (c is '"' or '\'')
            {
                i = SkipString(text, i);
            }
            else if (c == '(' && i + 1 < text.Length && text[i + 1] == ':')
            {
                var j = i;
                SkipTrivia(text, ref j);
                i = j > i ? j : i + 1;
            }
            else if (c is '(' or '[' or '{')
            {
                var inner = FindClosing(text, i);
                i = inner < 0 ? close : inner + 1;
            }
            else if (c == ',')
            {
                return i;
            }
            else
            {
                i++;
            }
        }

        return close;
    }

    // A Constant of the grammar: a string, an optionally negative number, a QName literal (#name), true(), or false().
    private static bool ReadConstant(
        string text,
        ref int i,
        int close,
        out PatternSegment constant,
        out string message,
        out int errorOffset
    )
    {
        message = string.Empty;
        constant = default;
        errorOffset = i;
        var start = i;
        if (i >= close)
        {
            message = "A map pattern entry needs a constant key.";
            return false;
        }

        var c = text[i];
        if (c is '"' or '\'')
        {
            var end = SkipString(text, i);
            if (end > close || text[end - 1] != c || end - i < 2)
            {
                message = "A string key of a map pattern is not closed.";
                return false;
            }

            i = end;
        }
        else if (c == '#')
        {
            i++;
            if (!ReadEqName(text, ref i, close))
            {
                message = "A QName key of a map pattern is # followed by a name.";
                return false;
            }
        }
        else if (c == '-' || IsDigit(c) || c == '.')
        {
            if (!ReadNumber(text, ref i, close))
            {
                message = "A map pattern key is not a number.";
                return false;
            }
        }
        else if (ReadBoolean(text, ref i, close))
        {
            // true() or false()
        }
        else
        {
            message = "A key of a map pattern must be a string, a number, a QName literal (#name), true(), or false().";
            return false;
        }

        constant = new PatternSegment(text.Substring(start, i - start), start);
        return true;
    }

    private static bool ReadBoolean(string text, ref int i, int close)
    {
        foreach (var word in new[] { "true", "false" })
        {
            if (string.CompareOrdinal(text, i, word, 0, word.Length) != 0)
            {
                continue;
            }

            var j = i + word.Length;
            SkipTrivia(text, ref j);
            if (j >= close || text[j] != '(')
            {
                return false;
            }

            j++;
            SkipTrivia(text, ref j);
            if (j >= close || text[j] != ')')
            {
                return false;
            }

            i = j + 1;
            return true;
        }

        return false;
    }

    // A NumericLiteral of XPath 4.0: decimal, with an exponent, hexadecimal (0x), or binary (0b), digits may be separated by underscores.
    private static bool ReadNumber(string text, ref int i, int close)
    {
        var j = i;
        if (text[j] == '-')
        {
            j++;
            SkipTrivia(text, ref j);
        }

        if (j + 1 < close && text[j] == '0' && text[j + 1] is 'x' or 'X' or 'b' or 'B')
        {
            var hex = text[j + 1] is 'x' or 'X';
            var k = j + 2;
            if (ReadDigits(text, ref k, close, hex) == 0)
            {
                return false;
            }

            i = k;
            return true;
        }

        var digits = ReadDigits(text, ref j, close, false);
        if (j < close && text[j] == '.')
        {
            j++;
            digits += ReadDigits(text, ref j, close, false);
        }

        if (digits == 0)
        {
            return false;
        }

        if (j < close && text[j] is 'e' or 'E')
        {
            var k = j + 1;
            if (k < close && text[k] is '+' or '-')
            {
                k++;
            }

            if (ReadDigits(text, ref k, close, false) == 0)
            {
                return false;
            }

            j = k;
        }

        i = j;
        return true;
    }

    private static int ReadDigits(string text, ref int i, int close, bool hex)
    {
        var count = 0;
        while (i < close)
        {
            var c = text[i];
            if (IsDigit(c) || (hex && c is (>= 'a' and <= 'f') or (>= 'A' and <= 'F')))
            {
                count++;
                i++;
            }
            else if (
                c == '_'
                && count > 0
                && i + 1 < close
                && (IsDigit(text[i + 1]) || hex && char.IsLetterOrDigit(text[i + 1]))
            )
            {
                i++;
            }
            else
            {
                break;
            }
        }

        return count;
    }

    private static bool ReadEqName(string text, ref int i, int close)
    {
        if (i + 1 < close && text[i] == 'Q' && text[i + 1] == '{')
        {
            var end = text.AsSpan(i).IndexOf('}');
            if (end < 0 || i + end >= close)
            {
                return false;
            }

            i += end + 1;
            return ReadNcName(text, ref i, close);
        }

        if (!ReadNcName(text, ref i, close))
        {
            return false;
        }

        if (i + 1 < close && text[i] == ':' && IsNameStart(text[i + 1]))
        {
            i++;
            return ReadNcName(text, ref i, close);
        }

        return true;
    }

    private static bool ReadNcName(string text, ref int i, int close)
    {
        if (i >= close || !IsNameStart(text[i]))
        {
            return false;
        }

        while (i < close && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-' or '.'))
        {
            i++;
        }

        return true;
    }

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_';

    /// <summary>Skips whitespace and comments (<c>(: ... :)</c>, which nest).</summary>
    private static void SkipTrivia(string text, ref int i)
    {
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            else if (text[i] == '(' && i + 1 < text.Length && text[i + 1] == ':')
            {
                var depth = 1;
                var j = i + 2;
                while (j < text.Length && depth > 0)
                {
                    if (text[j] == '(' && j + 1 < text.Length && text[j + 1] == ':')
                    {
                        depth++;
                        j += 2;
                    }
                    else if (text[j] == ':' && j + 1 < text.Length && text[j + 1] == ')')
                    {
                        depth--;
                        j += 2;
                    }
                    else
                    {
                        j++;
                    }
                }

                if (depth > 0)
                {
                    return;
                }

                i = j;
            }
            else
            {
                return;
            }
        }
    }

    // The offset after the string literal that starts at the offset; a doubled quote is an escaped quote.
    private static int SkipString(string text, int i)
    {
        var quote = text[i];
        var j = i + 1;
        while (j < text.Length)
        {
            if (text[j] == quote)
            {
                if (j + 1 < text.Length && text[j + 1] == quote)
                {
                    j += 2;
                    continue;
                }

                return j + 1;
            }

            j++;
        }

        return text.Length;
    }

    /// <summary>Finds the bracket that closes the one at the offset, skipping strings, comments, and nested brackets.</summary>
    /// <param name="text">The text.</param>
    /// <param name="open">The offset of the opening bracket.</param>
    /// <returns>The offset of the closing bracket, or -1.</returns>
    internal static int FindClosing(string text, int open)
    {
        var stack = new System.Collections.Generic.Stack<char>();
        var i = open;
        while (i < text.Length)
        {
            var c = text[i];
            if (c is '"' or '\'')
            {
                var end = SkipString(text, i);
                if (end > text.Length || text[end - 1] != c)
                {
                    return -1;
                }

                i = end;
                continue;
            }

            if (c == '(' && i + 1 < text.Length && text[i + 1] == ':')
            {
                var j = i;
                SkipTrivia(text, ref j);
                if (j == i)
                {
                    return -1;
                }

                i = j;
                continue;
            }

            switch (c)
            {
                case '(':
                    stack.Push(')');
                    break;
                case '[':
                    stack.Push(']');
                    break;
                case '{':
                    stack.Push('}');
                    break;
                case ')' or ']' or '}':
                    if (stack.Count == 0 || stack.Pop() != c)
                    {
                        return -1;
                    }

                    if (stack.Count == 0)
                    {
                        return i;
                    }

                    break;
                default:
                    break;
            }

            i++;
        }

        return -1;
    }
}
