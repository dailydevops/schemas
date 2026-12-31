namespace NetEvolve.Schemas.XQuery.Syntax;

using System;
using System.Text;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The value of a string literal of XQuery (XQuery 1.0, section 3.1.1): a doubled quote stands for one, and the five predefined entity
/// references and the character references (<c>&amp;#65;</c>, <c>&amp;#x41;</c>) stand for their character. XPath 2.0 has only the
/// first rule.
/// </summary>
internal static class XQueryStringLiterals
{
    /// <summary>Decodes a string literal.</summary>
    /// <param name="literal">The literal with its quotes, as it stands in the query text.</param>
    /// <param name="offset">The offset of the literal in the query text; diagnostics refer to it.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">A reference is not valid (XPST0003), or it names a character that XML does not allow (XQST0090).</exception>
    public static string Decode(ReadOnlySpan<char> literal, int offset)
    {
        var quote = literal[0];
        var content = literal.Slice(1, literal.Length - 2);
        if (content.IndexOf('&') < 0 && content.IndexOf(quote) < 0 && content.IndexOf('\r') < 0)
        {
            return content.ToString();
        }

        var builder = new StringBuilder(content.Length);
        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (c == quote)
            {
                // The lexer only lets a doubled quote through, so the second one is skipped.
                _ = builder.Append(quote);
                i++;
            }
            else if (c == '\r')
            {
                // End-of-line handling (XQuery 1.0, A.2.3): a line break in the text is one #xA; a character reference to #xD below stays.
                _ = builder.Append('\n');
                if (i + 1 < content.Length && content[i + 1] == '\n')
                {
                    i++;
                }
            }
            else if (c == '&')
            {
                i = AppendReference(builder, content, i, offset + 1);
            }
            else
            {
                _ = builder.Append(c);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Expands the references of the URI of a <c>Q{uri}local</c> name (the BracedURILiteral of XQuery 3.0, section A.1.1): the predefined entity
    /// references and the character references stand for their character; a quote and a line break stay as they are.
    /// </summary>
    /// <param name="content">The text between the braces, as it stands in the query text.</param>
    /// <param name="offset">The offset of the text in the query text; diagnostics refer to it.</param>
    /// <returns>The text with its references expanded.</returns>
    /// <exception cref="XPathException">A reference is not valid (XPST0003), or it names a character that XML does not allow (XQST0090).</exception>
    public static string DecodeReferences(ReadOnlySpan<char> content, int offset)
    {
        if (content.IndexOf('&') < 0)
        {
            return content.ToString();
        }

        var builder = new StringBuilder(content.Length);
        for (var i = 0; i < content.Length; i++)
        {
            if (content[i] == '&')
            {
                i = AppendReference(builder, content, i, offset);
            }
            else
            {
                _ = builder.Append(content[i]);
            }
        }

        return builder.ToString();
    }

    // Appends the character of the reference that starts at an index and returns the index of its semicolon.
    private static int AppendReference(StringBuilder builder, ReadOnlySpan<char> content, int start, int contentOffset)
    {
        var semicolon = content.Slice(start).IndexOf(';');
        if (semicolon < 0)
        {
            throw Syntax("A reference is not closed by a semicolon.", contentOffset + start, content.Length - start);
        }

        var end = start + semicolon;
        var length = semicolon + 1;
        var name = content.Slice(start + 1, semicolon - 1);
        switch (name)
        {
            case "lt":
                _ = builder.Append('<');
                return end;
            case "gt":
                _ = builder.Append('>');
                return end;
            case "amp":
                _ = builder.Append('&');
                return end;
            case "quot":
                _ = builder.Append('"');
                return end;
            case "apos":
                _ = builder.Append('\'');
                return end;
        }

        if (name.Length == 0 || name[0] != '#')
        {
            throw Syntax(
                $"'{content.Slice(start, length).ToString()}' is not a predefined entity reference.",
                contentOffset + start,
                length
            );
        }

        var hex = name.Length > 1 && name[1] == 'x';
        var digits = name.Slice(hex ? 2 : 1);
        if (!TryParseCodePoint(digits, hex, out var codePoint))
        {
            throw Syntax(
                $"'{content.Slice(start, length).ToString()}' is not a character reference.",
                contentOffset + start,
                length
            );
        }

        if (!IsXmlChar(codePoint))
        {
            throw XQueryErrors.CreateException(
                XQueryErrorCodes.IllegalCharacterReference,
                $"The character reference '{content.Slice(start, length).ToString()}' names a character that XML does not allow.",
                contentOffset + start,
                length
            );
        }

        _ = builder.Append(char.ConvertFromUtf32((int)codePoint));
        return end;
    }

    // Digits only, at least one; a value that overflows is reported as a code point that no character has.
    private static bool TryParseCodePoint(ReadOnlySpan<char> digits, bool hex, out long codePoint)
    {
        codePoint = 0;
        if (digits.Length == 0)
        {
            return false;
        }

        foreach (var d in digits)
        {
            int value;
            if (d is >= '0' and <= '9')
            {
                value = d - '0';
            }
            else if (hex && d is >= 'a' and <= 'f')
            {
                value = d - 'a' + 10;
            }
            else if (hex && d is >= 'A' and <= 'F')
            {
                value = d - 'A' + 10;
            }
            else
            {
                return false;
            }

            codePoint = Math.Min((codePoint * (hex ? 16 : 10)) + value, int.MaxValue);
        }

        return true;
    }

    // Char of the XML 1.0 grammar: #x9 | #xA | #xD | [#x20-#xD7FF] | [#xE000-#xFFFD] | [#x10000-#x10FFFF].
    private static bool IsXmlChar(long c) =>
        c is 0x9 or 0xA or 0xD or (>= 0x20 and <= 0xD7FF) or (>= 0xE000 and <= 0xFFFD) or (>= 0x10000 and <= 0x10FFFF);

    private static XPathException Syntax(string message, int offset, int length) =>
        XQueryErrors.CreateException(XQueryErrorCodes.Syntax, message, offset, length);
}
