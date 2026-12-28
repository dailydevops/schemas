namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

using System;
using System.Text;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>
/// Reads the direct comment, processing instruction, and CDATA section constructors (XQuery 1.0, sections 3.7.1.4 to 3.7.1.6). Their content is
/// literal: no reference is decoded and no brace is special. A line end in the content is one <c>#xA</c> (A.2.3). The grammar excludes <c>--</c>
/// in a comment, a target of <c>xml</c> in any letter case, and a target that is not followed by white space or <c>?&gt;</c>; each is a syntax error.
/// </summary>
internal static class DirectOtherScanner
{
    private const string CommentStart = "<!--";
    private const string CommentEnd = "-->";
    private const string PiStart = "<?";
    private const string PiEnd = "?>";
    private const string CdataStart = "<![CDATA[";
    private const string CdataEnd = "]]>";

    /// <summary>Gets a value indicating that a comment or a processing instruction starts at the position.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The position of the less-than sign.</param>
    /// <returns><see langword="true"/> for <c>&lt;!--</c> and for <c>&lt;?</c>.</returns>
    public static bool StartsConstructor(ReadOnlySpan<char> text, int position) =>
        text.Slice(position).StartsWith(CommentStart.AsSpan(), StringComparison.Ordinal)
        || text.Slice(position).StartsWith(PiStart.AsSpan(), StringComparison.Ordinal);

    /// <summary>Gets a value indicating that a CDATA section starts at the position.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The position of the less-than sign.</param>
    /// <returns><see langword="true"/> for <c>&lt;![CDATA[</c>.</returns>
    public static bool StartsCdata(ReadOnlySpan<char> text, int position) =>
        text.Slice(position).StartsWith(CdataStart.AsSpan(), StringComparison.Ordinal);

    /// <summary>Reads a comment or a processing instruction and moves the position behind it.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The position of the less-than sign; it moves behind the constructor.</param>
    /// <returns>The constructor.</returns>
    public static DirectOtherExpression Read(ReadOnlySpan<char> text, ref int position)
    {
        var start = position;
        return text.Slice(position).StartsWith(CommentStart.AsSpan(), StringComparison.Ordinal)
            ? ReadComment(text, ref position, start)
            : ReadProcessingInstruction(text, ref position, start);
    }

    /// <summary>Reads a CDATA section and appends its characters to the literal text of the element content.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The position of the less-than sign; it moves behind the section.</param>
    /// <param name="literal">The literal text that the characters join.</param>
    public static void ReadCdata(ReadOnlySpan<char> text, ref int position, StringBuilder literal)
    {
        position += CdataStart.Length;
        _ = ReadUntil(text, ref position, CdataEnd, literal, "The CDATA section is not closed.");
    }

    private static DirectOtherExpression ReadComment(ReadOnlySpan<char> text, ref int position, int start)
    {
        position += CommentStart.Length;
        var content = new StringBuilder();
        while (true)
        {
            if (position >= text.Length)
            {
                throw DirectConstructorScanner.Syntax("The comment is not closed.", start);
            }

            if (text[position] == '-' && position + 1 < text.Length && text[position + 1] == '-')
            {
                // `--` only ends the comment as `-->`; inside the content (and before the closing `>` as in `--->`) it is not allowed.
                if (position + 2 < text.Length && text[position + 2] == '>')
                {
                    position += CommentEnd.Length;
                    break;
                }

                throw DirectConstructorScanner.Syntax("A comment cannot contain '--'.", position);
            }

            AppendOne(text, ref position, content);
        }

        return new DirectOtherExpression(
            new SourceSpan(start, position - start),
            DirectOtherKind.Comment,
            null,
            content.ToString()
        );
    }

    private static DirectOtherExpression ReadProcessingInstruction(ReadOnlySpan<char> text, ref int position, int start)
    {
        position += PiStart.Length;
        var targetStart = position;
        if (position >= text.Length || !XmlNames.IsNCNameStart(text[position]))
        {
            throw DirectConstructorScanner.Syntax("A processing instruction starts with a target name.", position);
        }

        while (position < text.Length && XmlNames.IsNCNameChar(text[position]) && text[position] != ':')
        {
            position++;
        }

        var target = text.Slice(targetStart, position - targetStart).ToString();
        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            throw DirectConstructorScanner.Syntax(
                "The target of a processing instruction cannot be 'xml'.",
                targetStart
            );
        }

        var content = new StringBuilder();
        if (position + 1 < text.Length && text[position] == '?' && text[position + 1] == '>')
        {
            position += PiEnd.Length;
        }
        else
        {
            if (position >= text.Length || text[position] is not (' ' or '\t' or '\r' or '\n'))
            {
                throw DirectConstructorScanner.Syntax(
                    "The target is followed by white space or '?>'.",
                    Math.Min(position, text.Length)
                );
            }

            while (position < text.Length && text[position] is ' ' or '\t' or '\r' or '\n')
            {
                position++;
            }

            _ = ReadUntil(text, ref position, PiEnd, content, "The processing instruction is not closed.");
        }

        return new DirectOtherExpression(
            new SourceSpan(start, position - start),
            DirectOtherKind.ProcessingInstruction,
            target,
            content.ToString()
        );
    }

    // Reads characters up to the terminator and moves behind it; the terminator is not part of the text.
    private static int ReadUntil(
        ReadOnlySpan<char> text,
        ref int position,
        string terminator,
        StringBuilder content,
        string unclosed
    )
    {
        var open = position;
        while (true)
        {
            if (position >= text.Length)
            {
                throw DirectConstructorScanner.Syntax(unclosed, open);
            }

            if (text.Slice(position).StartsWith(terminator.AsSpan(), StringComparison.Ordinal))
            {
                position += terminator.Length;
                return content.Length;
            }

            AppendOne(text, ref position, content);
        }
    }

    // One character of literal content: a line end is #xA; other characters must be XML characters.
    private static void AppendOne(ReadOnlySpan<char> text, ref int position, StringBuilder content)
    {
        if (text[position] == '\r')
        {
            _ = content.Append('\n');
            position += position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;
            return;
        }

        DirectConstructorScanner.AppendCharacter(text, ref position, content);
    }
}
