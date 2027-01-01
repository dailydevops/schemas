namespace NetEvolve.Schemas.XQuery.Syntax;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// A reader over the query text for the part in front of the body: the version declaration and the declarations of the prolog. The
/// XPath lexer does not read them because they hold words that are not XPath. Blanks are white space and XQuery comments
/// (<c>(: ... :)</c>, nestable). Every syntax error is XPST0003 with an offset into the whole text.
/// </summary>
internal sealed class PrologCursor
{
    private int _position;

    /// <summary>Initializes a new instance of the <see cref="PrologCursor"/> class.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The offset where reading starts.</param>
    /// <param name="level">The language level of the module.</param>
    /// <param name="schemaResolver">The resolver of <c>import schema</c>, <see langword="null"/> when the host did not opt in to schema awareness.</param>
    public PrologCursor(
        string text,
        int position,
        XQueryVersion level = XQueryVersion.V10,
        BoundSchemaResolver? schemaResolver = null
    )
    {
        SchemaResolver = schemaResolver;
        Level = level;
        Text = text;
        _position = position;
    }

    /// <summary>Gets the resolver of <c>import schema</c>; <see langword="null"/> keeps the declaration the static error XQST0009.</summary>
    public BoundSchemaResolver? SchemaResolver { get; }

    /// <summary>Gets the language level of the module; a declaration parser reads expressions with its grammar.</summary>
    public XQueryVersion Level { get; }

    /// <summary>Gets the whole query text.</summary>
    public string Text { get; }

    /// <summary>Gets the offset of the next unread character.</summary>
    public int Position => _position;

    /// <summary>Gets a value indicating whether only blanks are left.</summary>
    /// <exception cref="XPathException">A comment is not closed (XPST0003).</exception>
    public bool AtEnd => Skip(_position) >= Text.Length;

    /// <summary>Moves back to an offset that <see cref="Position"/> returned.</summary>
    /// <param name="position">The offset.</param>
    public void Reset(int position) => _position = position;

    /// <summary>Skips white space and comments.</summary>
    /// <exception cref="XPathException">A comment is not closed (XPST0003).</exception>
    public void SkipBlanks() => _position = Skip(_position);

    /// <summary>Reads a keyword after the blanks; the position stays where it was when the next word is another one.</summary>
    /// <param name="word">The keyword.</param>
    /// <returns><see langword="true"/> when the next word is the keyword and was consumed.</returns>
    /// <exception cref="XPathException">A comment is not closed (XPST0003).</exception>
    public bool TryReadWord(string word)
    {
        var start = Skip(_position);
        if (
            string.CompareOrdinal(Text, start, word, 0, word.Length) != 0
            || (start + word.Length < Text.Length && IsNameChar(Text[start + word.Length]))
        )
        {
            return false;
        }

        _position = start + word.Length;
        return true;
    }

    /// <summary>Returns the next word after the blanks without consuming it.</summary>
    /// <returns>The word, the empty string when the next character does not start one.</returns>
    /// <exception cref="XPathException">A comment is not closed (XPST0003).</exception>
    public string PeekWord()
    {
        var start = Skip(_position);
        var end = start;
        while (end < Text.Length && IsNameChar(Text[end]))
        {
            end++;
        }

        return Text.Substring(start, end - start);
    }

    /// <summary>Reads a string literal after the blanks and decodes it.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">There is no closed literal (XPST0003), or it holds a reference that is not valid.</exception>
    public string ReadStringLiteral() => ReadStringLiteral(out _);

    /// <summary>Reads a string literal after the blanks and decodes it.</summary>
    /// <param name="span">The offset and length of the literal with its quotes.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">There is no closed literal (XPST0003), or it holds a reference that is not valid.</exception>
    public string ReadStringLiteral(out SourceSpan span)
    {
        var start = Skip(_position);
        if (start >= Text.Length || (Text[start] != '"' && Text[start] != '\''))
        {
            throw Failure("A string literal is expected.", start);
        }

        var quote = Text[start];
        var i = start + 1;
        while (i < Text.Length)
        {
            if (Text[i] == quote)
            {
                if (i + 1 >= Text.Length || Text[i + 1] != quote)
                {
                    span = new SourceSpan(start, i + 1 - start);
                    var value = XQueryStringLiterals.Decode(Text.AsSpan(start, i + 1 - start), start);
                    _position = i + 1;
                    return value;
                }

                i++;
            }

            i++;
        }

        throw Failure("The string literal is not closed.", start);
    }

    /// <summary>Consumes the separator <c>;</c> after the blanks.</summary>
    /// <exception cref="XPathException">The next character is another one (XPST0003).</exception>
    public void ExpectSeparator()
    {
        var start = Skip(_position);
        if (start >= Text.Length || Text[start] != ';')
        {
            throw Failure("A ';' is expected.", start);
        }

        _position = start + 1;
    }

    /// <summary>Creates the XPST0003 exception for an offset.</summary>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the text.</param>
    /// <returns>The exception.</returns>
    public XPathException Failure(string message, int offset) =>
        XQueryErrors.CreateException(XQueryErrorCodes.Syntax, message, offset, offset < Text.Length ? 1 : 0);

    // The offset of the first character after white space and comments.
    private int Skip(int from)
    {
        var i = from;
        while (i < Text.Length)
        {
            var c = Text[i];
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                i++;
            }
            else if (c == '(' && i + 1 < Text.Length && Text[i + 1] == ':')
            {
                i = SkipComment(i);
            }
            else
            {
                break;
            }
        }

        return i;
    }

    // Comments nest; returns the offset behind the closing delimiter.
    private int SkipComment(int open)
    {
        var depth = 0;
        var i = open;
        while (i + 1 < Text.Length)
        {
            if (Text[i] == '(' && Text[i + 1] == ':')
            {
                depth++;
                i += 2;
            }
            else if (Text[i] == ':' && Text[i + 1] == ')')
            {
                depth--;
                i += 2;
                if (depth == 0)
                {
                    return i;
                }
            }
            else
            {
                i++;
            }
        }

        throw Failure("The comment is not closed.", open);
    }

    // A character of a name; the colon is included so that `xquery:x` is not read as the keyword `xquery`.
    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ':';
}
