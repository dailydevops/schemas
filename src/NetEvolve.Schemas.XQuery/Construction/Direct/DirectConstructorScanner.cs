namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.DirectOther;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Syntax;
using NetEvolve.Schemas.XQuery.Syntax.Lexer;

/// <summary>
/// Reads a direct element constructor (XQuery 1.0, section 3.7.1) from the query text. The XPath lexer has one mode, so the scanner reads the start tag,
/// the element content, and the attribute values by hand, with a <see cref="XQueryModeStack"/> for the states of appendix A.2.2, and hands the text of
/// an enclosed expression to the XPath parser: <c>{</c> switches to the operator mode, the matching <c>}</c> switches back.
/// </summary>
/// <remarks>
/// A malformed constructor is the error XPST0003, and the depth of the nesting is bounded (<see cref="MaxElementDepth"/> for elements, the parser limit
/// for the expressions inside), so unbalanced or hostile input never overflows the stack. Direct comments, processing instructions, and CDATA sections
/// are read by <see cref="DirectOther.DirectOtherScanner"/>; any other <c>&lt;!</c> or <c>&lt;?</c> in content is XPST0003.
/// </remarks>
internal static class DirectConstructorScanner
{
    /// <summary>The deepest nesting of direct elements in one constructor.</summary>
    internal const int MaxElementDepth = 100;

    // Two modes per level at most: the content of the element and the operator mode of an enclosed expression.
    private const int MaxModes = (2 * MaxElementDepth) + 4;

    // The longest reference the scanner looks at: "&#x10FFFF;" with room for leading zeros.
    private const int MaxReferenceLength = 32;

    /// <summary>Tries to read a direct element constructor at the current token.</summary>
    /// <param name="parser">The parser; it stays unchanged when the token does not start a constructor.</param>
    /// <param name="expression">The constructor when one was read.</param>
    /// <returns><see langword="true"/> when the constructor was read and consumed.</returns>
    /// <exception cref="XPathException">The constructor is not valid (XPST0003 or a static error of the constructor).</exception>
    public static bool TryScan(ref ExpressionParser parser, out Expression? expression)
    {
        expression = null;
        var text = parser.Text;
        var offset = parser.Current.Span.Offset;

        // `<` followed by a name start is a constructor; `<=`, `<<`, and `< a` are never at a primary position.
        if (offset + 1 >= text.Length || text[offset] != '<' || !XmlNames.IsNCNameStart(text[offset + 1]))
        {
            return false;
        }

        var stack = new XQueryModeStack(MaxModes);
        var position = offset;
        var element = ScanElement(ref parser, text, ref position, stack, 0);
        parser.ResumeAt(position, afterOperand: true);
        expression = element;
        return true;
    }

    private static DirectElementExpression ScanElement(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        ref int position,
        XQueryModeStack stack,
        int depth
    )
    {
        var start = position;
        if (depth >= MaxElementDepth || !HasStack() || !stack.TryPush(XQueryLexerMode.StartTag))
        {
            throw Syntax("Direct constructors are nested too deeply.", start);
        }

        position++;
        var name = ReadQName(text, ref position);
        List<DirectAttribute> attributes = [];
        bool empty;
        while (true)
        {
            var separated = SkipWhitespace(text, ref position);
            if (position >= text.Length)
            {
                throw Syntax("The start tag is not closed.", position);
            }

            var c = text[position];
            if (c == '>')
            {
                position++;
                empty = false;
                break;
            }

            if (c == '/')
            {
                if (position + 1 >= text.Length || text[position + 1] != '>')
                {
                    throw Syntax("'/' in a start tag must be followed by '>'.", position);
                }

                position += 2;
                empty = true;
                break;
            }

            if (!separated)
            {
                throw Syntax("Attributes are separated by whitespace.", position);
            }

            attributes.Add(ScanAttribute(ref parser, text, ref position, stack));
        }

        _ = stack.Pop();
        List<DirectPart> content = [];
        if (!empty)
        {
            _ = stack.TryPush(XQueryLexerMode.ElementContent);
            ScanContent(ref parser, text, ref position, stack, depth, name, content);
            _ = stack.Pop();
        }

        return new DirectElementExpression(new SourceSpan(start, position - start), name, attributes, content);
    }

    private static DirectAttribute ScanAttribute(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        ref int position,
        XQueryModeStack stack
    )
    {
        var name = ReadQName(text, ref position);
        _ = SkipWhitespace(text, ref position);
        if (position >= text.Length || text[position] != '=')
        {
            throw Syntax("An attribute name is followed by '='.", position);
        }

        position++;
        _ = SkipWhitespace(text, ref position);
        if (position >= text.Length || text[position] is not ('"' or '\''))
        {
            throw Syntax("An attribute value starts with a quotation mark or an apostrophe.", position);
        }

        var quote = text[position];
        var valueStart = position;
        position++;
        var parts = ScanAttributeValue(ref parser, text, ref position, quote, stack);
        var attribute = new DirectAttribute(name, parts);
        if (attribute.IsNamespaceDeclaration)
        {
            foreach (var part in parts)
            {
                if (part.IsEnclosed)
                {
                    throw XQueryErrors.CreateException(
                        "XQST0022",
                        "The value of a namespace declaration attribute is a literal and has no enclosed expression.",
                        valueStart,
                        position - valueStart
                    );
                }
            }
        }

        return attribute;
    }

    // AttributeValueContent: literal characters, `{{`, `}}`, references, and enclosed expressions, up to the closing delimiter.
    private static List<DirectPart> ScanAttributeValue(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        ref int position,
        char quote,
        XQueryModeStack stack
    )
    {
        if (!stack.TryPush(quote == '"' ? XQueryLexerMode.QuotAttributeValue : XQueryLexerMode.AposAttributeValue))
        {
            throw Syntax("Direct constructors are nested too deeply.", position);
        }

        List<DirectPart> parts = [];
        var literal = new StringBuilder();
        while (true)
        {
            if (position >= text.Length)
            {
                throw Syntax("The attribute value is not closed.", position);
            }

            var c = text[position];
            if (c == quote)
            {
                if (position + 1 < text.Length && text[position + 1] == quote)
                {
                    _ = literal.Append(quote);
                    position += 2;
                    continue;
                }

                position++;
                break;
            }

            switch (c)
            {
                case '{':
                    if (position + 1 < text.Length && text[position + 1] == '{')
                    {
                        _ = literal.Append('{');
                        position += 2;
                    }
                    else
                    {
                        Flush(parts, literal, false);
                        parts.Add(DirectPart.FromEnclosed(ParseEnclosed(ref parser, text, ref position, stack)));
                    }

                    break;
                case '}':
                    if (position + 1 < text.Length && text[position + 1] == '}')
                    {
                        _ = literal.Append('}');
                        position += 2;
                        break;
                    }

                    throw Syntax("A closing brace is written '}}' in an attribute value.", position);
                case '<':
                    throw Syntax("'<' is not allowed in an attribute value.", position);
                case '&':
                    AppendReference(text, ref position, literal);
                    break;
                case '\r':
                    // Line-end handling and attribute value normalization (3.7.1.1): a line break is one space.
                    _ = literal.Append(' ');
                    position += position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;
                    break;
                case '\n':
                case '\t':
                    _ = literal.Append(' ');
                    position++;
                    break;
                default:
                    AppendCharacter(text, ref position, literal);
                    break;
            }
        }

        Flush(parts, literal, false);
        _ = stack.Pop();
        return parts;
    }

    // DirElemContent up to the end tag of the element that is being read.
    private static void ScanContent(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        ref int position,
        XQueryModeStack stack,
        int depth,
        QualifiedName name,
        List<DirectPart> content
    )
    {
        var literal = new StringBuilder();
        var hasReference = false;
        while (true)
        {
            if (position >= text.Length)
            {
                throw Syntax($"The element '{Display(name)}' is not closed.", position);
            }

            var c = text[position];
            switch (c)
            {
                case '<':
                    if (position + 1 < text.Length && text[position + 1] == '/')
                    {
                        Flush(content, literal, !hasReference);
                        ReadEndTag(text, ref position, name, parser.Version);
                        return;
                    }

                    if (DirectOtherScanner.StartsCdata(text, position))
                    {
                        // A CDATA section joins the adjacent text; whitespace inside it is never boundary whitespace (3.7.1.6).
                        DirectOtherScanner.ReadCdata(text, ref position, literal);
                        hasReference = true;
                        break;
                    }

                    if (DirectOtherScanner.StartsConstructor(text, position))
                    {
                        Flush(content, literal, !hasReference);
                        hasReference = false;
                        content.Add(DirectPart.FromElement(DirectOtherScanner.Read(text, ref position)));
                        break;
                    }

                    if (position + 1 < text.Length && XmlNames.IsNCNameStart(text[position + 1]))
                    {
                        Flush(content, literal, !hasReference);
                        hasReference = false;
                        content.Add(
                            DirectPart.FromElement(ScanElement(ref parser, text, ref position, stack, depth + 1))
                        );
                        break;
                    }

                    throw Syntax("'<' in element content starts an element or an end tag.", position);
                case '{':
                    if (position + 1 < text.Length && text[position + 1] == '{')
                    {
                        _ = literal.Append('{');
                        position += 2;
                    }
                    else
                    {
                        Flush(content, literal, !hasReference);
                        hasReference = false;
                        content.Add(DirectPart.FromEnclosed(ParseEnclosed(ref parser, text, ref position, stack)));
                    }

                    break;
                case '}':
                    if (position + 1 < text.Length && text[position + 1] == '}')
                    {
                        _ = literal.Append('}');
                        position += 2;
                        break;
                    }

                    throw Syntax("A closing brace is written '}}' in element content.", position);
                case '&':
                    AppendReference(text, ref position, literal);
                    hasReference = true;
                    break;
                case '\r':
                    // End-of-line handling (A.2.3): a line break in the text is one #xA.
                    _ = literal.Append('\n');
                    position += position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;
                    break;
                default:
                    AppendCharacter(text, ref position, literal);
                    break;
            }
        }
    }

    private static void ReadEndTag(ReadOnlySpan<char> text, ref int position, QualifiedName name, XPathVersion version)
    {
        var tag = position;
        position += 2;
        var closing = ReadQName(text, ref position);
        _ = SkipWhitespace(text, ref position);
        if (position >= text.Length || text[position] != '>')
        {
            throw Syntax("An end tag ends with '>'.", position);
        }

        position++;
        if (
            !string.Equals(closing.Prefix, name.Prefix, StringComparison.Ordinal)
            || !string.Equals(closing.LocalName, name.LocalName, StringComparison.Ordinal)
        )
        {
            // XQuery 3.0 names the mismatch XQST0118; XQuery 1.0 reports it as a syntax error.
            var message = $"The end tag '{Display(closing)}' does not match the start tag '{Display(name)}'.";
            throw version >= XPathVersion.V30
                ? XQueryErrors.CreateException("XQST0118", message, tag, position - tag)
                : Syntax(message, tag);
        }
    }

    // `{` Expr `}`: the XPath parser reads the expression in the operator mode; the position moves behind the closing brace.
    private static Expression ParseEnclosed(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        ref int position,
        XQueryModeStack stack
    )
    {
        if (!stack.TryPush(XQueryLexerMode.Operator))
        {
            throw Syntax("Direct constructors are nested too deeply.", position);
        }

        var open = position;
        parser.ResumeAt(position + 1);
        var expression = EnclosedExpressions.Parse(ref parser, open);
        var close = parser.Current.Span.Offset;
        if (parser.Current.Span.Length != 1 || close >= text.Length || text[close] != '}')
        {
            throw parser.Failure();
        }

        position = close + 1;
        _ = stack.Pop();
        return expression;
    }

    private static void Flush(List<DirectPart> parts, StringBuilder literal, bool mayBeBoundary)
    {
        if (literal.Length == 0)
        {
            return;
        }

        var value = literal.ToString();
        _ = literal.Clear();
        parts.Add(DirectPart.FromText(value, mayBeBoundary && IsWhitespaceOnly(value)));
    }

    private static bool IsWhitespaceOnly(string value)
    {
        foreach (var c in value)
        {
            if (c is not (' ' or '\t' or '\r' or '\n'))
            {
                return false;
            }
        }

        return true;
    }

    // A reference is decoded by the decoder of string literals, which knows the five predefined entities and the character references.
    private static void AppendReference(ReadOnlySpan<char> text, ref int position, StringBuilder literal)
    {
        var start = position;
        var end = -1;
        for (var i = start + 1; i < text.Length && i - start <= MaxReferenceLength; i++)
        {
            var c = text[i];
            if (c == ';')
            {
                end = i;
                break;
            }

            if (!((c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9') || c == '#'))
            {
                break;
            }
        }

        if (end < 0)
        {
            throw Syntax("A reference is closed by a semicolon.", start);
        }

        var reference = text.Slice(start, end - start + 1).ToString();
        _ = literal.Append(XQueryStringLiterals.Decode(("\"" + reference + "\"").AsSpan(), start - 1));
        position = end + 1;
    }

    // A literal character; it must be a character of XML, and a surrogate must be part of a pair.
    internal static void AppendCharacter(ReadOnlySpan<char> text, ref int position, StringBuilder literal)
    {
        var c = text[position];
        if (char.IsHighSurrogate(c))
        {
            if (position + 1 >= text.Length || !char.IsLowSurrogate(text[position + 1]))
            {
                throw Syntax("The text has an unpaired surrogate.", position);
            }

            _ = literal.Append(c).Append(text[position + 1]);
            position += 2;
            return;
        }

        if (char.IsLowSurrogate(c) || c is '\uFFFE' or '\uFFFF' || (c < ' ' && c is not ('\t' or '\n')))
        {
            throw Syntax("The text has a character that XML does not allow.", position);
        }

        _ = literal.Append(c);
        position++;
    }

    private static QualifiedName ReadQName(ReadOnlySpan<char> text, ref int position)
    {
        var start = position;
        if (position >= text.Length || !XmlNames.IsNCNameStart(text[position]))
        {
            throw Syntax("A name is expected.", position);
        }

        while (position < text.Length && (text[position] == ':' || XmlNames.IsNCNameChar(text[position])))
        {
            position++;
        }

        var name = text.Slice(start, position - start);
        var colon = name.IndexOf(':');
        var span = new SourceSpan(start, position - start);
        if (colon < 0)
        {
            return new QualifiedName(span, null, name.ToString());
        }

        var prefix = name.Slice(0, colon);
        var local = name.Slice(colon + 1);
        if (!XmlNames.IsNCName(prefix) || !XmlNames.IsNCName(local))
        {
            throw Syntax("A name has at most one colon between two NCNames.", start);
        }

        return new QualifiedName(span, prefix.ToString(), local.ToString());
    }

    private static bool SkipWhitespace(ReadOnlySpan<char> text, ref int position)
    {
        var start = position;
        while (position < text.Length && text[position] is ' ' or '\t' or '\r' or '\n')
        {
            position++;
        }

        return position > start;
    }

    private static string Display(QualifiedName name) =>
        name.Prefix is null ? name.LocalName : name.Prefix + ":" + name.LocalName;

    private static bool HasStack()
    {
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return true;
        }
        catch (InsufficientExecutionStackException)
        {
            return false;
        }
    }

    internal static XPathException Syntax(string message, int offset) =>
        XQueryErrors.CreateException(XQueryErrorCodes.Syntax, message, offset, 1);
}
