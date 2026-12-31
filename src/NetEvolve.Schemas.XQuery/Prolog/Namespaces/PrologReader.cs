namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using System;
using System.Text;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Casting.Other;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The reading steps that the prolog declaration parsers share; every syntax error is XPST0003 at the offset where reading stopped.</summary>
internal static class PrologReader
{
    /// <summary>Reads an <c>NCName</c> after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <returns>The name.</returns>
    public static string ReadNcName(PrologCursor cursor) => ReadNcName(cursor, out _);

    /// <summary>Reads an <c>NCName</c> after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="span">The offset and length of the name.</param>
    /// <returns>The name.</returns>
    public static string ReadNcName(PrologCursor cursor, out SourceSpan span)
    {
        cursor.SkipBlanks();
        var text = cursor.Text;
        var start = cursor.Position;
        var end = start;
        while (end < text.Length && XmlNames.IsNCNameChar(text[end]))
        {
            end++;
        }

        var name = text.Substring(start, end - start);
        if (name.Length == 0 || !XmlNames.IsNCNameStart(name[0]))
        {
            throw cursor.Failure("A name without a colon is expected.", start);
        }

        cursor.Reset(end);
        span = new SourceSpan(start, end - start);
        return name;
    }

    /// <summary>Reads a lexical <c>QName</c> after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="span">The offset and length of the name.</param>
    /// <param name="prefix">The prefix, the empty string when the name has none.</param>
    /// <returns>The local name.</returns>
    public static string ReadQName(PrologCursor cursor, out SourceSpan span, out string prefix)
    {
        var first = ReadNcName(cursor, out var firstSpan);
        if (cursor.Position < cursor.Text.Length && cursor.Text[cursor.Position] == ':')
        {
            cursor.Reset(cursor.Position + 1);
            var local = ReadNcName(cursor, out var localSpan);
            if (localSpan.Offset != firstSpan.Offset + firstSpan.Length + 1)
            {
                throw cursor.Failure("A name has no blanks around its colon.", localSpan.Offset);
            }

            prefix = first;
            span = new SourceSpan(firstSpan.Offset, localSpan.Offset + localSpan.Length - firstSpan.Offset);
            return local;
        }

        prefix = string.Empty;
        span = firstSpan;
        return first;
    }

    /// <summary>
    /// Reads an <c>EQName</c> after the blanks: a lexical <c>QName</c>, or from XQuery 3.0 on a <c>Q{uri}local</c> name, whose URI is
    /// returned with its white space collapsed and whose prefix is the empty string.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="span">The offset and length of the name.</param>
    /// <param name="prefix">The prefix, the empty string when the name has none.</param>
    /// <param name="namespaceUri">The URI of a <c>Q{uri}local</c> name, <see langword="null"/> for every other name.</param>
    /// <returns>The local name.</returns>
    public static string ReadEQName(
        PrologCursor cursor,
        out SourceSpan span,
        out string prefix,
        out string? namespaceUri
    )
    {
        cursor.SkipBlanks();
        var text = cursor.Text;
        var start = cursor.Position;
        if (
            cursor.Level < XQueryVersion.V30
            || start + 1 >= text.Length
            || text[start] != 'Q'
            || text[start + 1] != '{'
        )
        {
            namespaceUri = null;
            return ReadQName(cursor, out span, out prefix);
        }

        var close = text.IndexOfAny(['{', '}'], start + 2);
        if (close < 0 || text[close] == '{')
        {
            throw cursor.Failure(
                "A 'Q{' name has a closing brace without a brace inside.",
                close < 0 ? text.Length : close
            );
        }

        // The local name follows the brace without blanks.
        if (close + 1 >= text.Length || !XmlNames.IsNCNameStart(text[close + 1]))
        {
            throw cursor.Failure("A name without a colon follows the brace of a 'Q{' name.", close + 1);
        }

        namespaceUri = Collapse(
            XQueryStringLiterals.DecodeReferences(text.AsSpan(start + 2, close - start - 2), start + 2)
        );
        cursor.Reset(close + 1);
        var local = ReadNcName(cursor, out var localSpan);
        prefix = string.Empty;
        span = new SourceSpan(start, localSpan.Offset + localSpan.Length - start);
        return local;
    }

    /// <summary>Consumes a single character after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="expected">The character.</param>
    public static void Expect(PrologCursor cursor, char expected)
    {
        cursor.SkipBlanks();
        var position = cursor.Position;
        if (position >= cursor.Text.Length || cursor.Text[position] != expected)
        {
            throw cursor.Failure($"A '{expected}' is expected.", position);
        }

        cursor.Reset(position + 1);
    }

    /// <summary>Reads one of the keywords after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="words">The accepted keywords.</param>
    /// <returns>The keyword that was read.</returns>
    public static string ReadKeyword(PrologCursor cursor, params string[] words)
    {
        foreach (var word in words)
        {
            if (cursor.TryReadWord(word))
            {
                return word;
            }
        }

        cursor.SkipBlanks();
        throw cursor.Failure($"One of '{string.Join("', '", words)}' is expected.", cursor.Position);
    }

    /// <summary>Consumes a keyword after the blanks.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="word">The keyword.</param>
    public static void ExpectKeyword(PrologCursor cursor, string word) => _ = ReadKeyword(cursor, word);

    /// <summary>
    /// Reads a <c>URILiteral</c> after the blanks: the string literal is decoded first, then its white space is collapsed. A non-empty value that
    /// is not in the lexical space of <c>xs:anyURI</c> is XQST0046.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    /// <param name="span">The offset and length of the literal with its quotes.</param>
    /// <returns>The value.</returns>
    public static string ReadUriLiteral(PrologCursor cursor, out SourceSpan span)
    {
        var collapsed = Collapse(cursor.ReadStringLiteral(out span));
        if (
            collapsed.Length != 0
            && OtherConversions.ToAnyUri(XdmItem.FromString(collapsed), out _) == CastStatus.InvalidLexical
        )
        {
            throw XQueryErrors.CreateException(
                PrologErrorCodes.InvalidUri,
                $"The value '{collapsed}' is not a valid URI.",
                span.Offset,
                span.Length
            );
        }

        return collapsed;
    }

    /// <summary>The whitespace facet collapse of <c>xs:anyURI</c>: leading and trailing white space is removed and a run inside becomes one space.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The collapsed value.</returns>
    internal static string Collapse(string value)
    {
        var result = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var c in value)
        {
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                pendingSpace = result.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    _ = result.Append(' ');
                    pendingSpace = false;
                }

                _ = result.Append(c);
            }
        }

        return result.ToString();
    }
}
