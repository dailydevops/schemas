namespace NetEvolve.Schemas.XQuery.Construction.StringConstructor;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>
/// Reads the string constructor of XQuery 3.1 (section 3.16): <c>``[</c>, fixed text with <c>`{ Expr? }`</c> interpolations, and <c>]``</c>.
/// The fixed text is literal: it ends at the first <c>]``</c>, an interpolation starts at the first <c>`{</c>, and no other character, brace and
/// bracket included, is special. The XPath parser reads every interpolation, so a nested constructor or a string literal that holds <c>}`</c> works.
/// The result is the string template node of XPath 4.0: an interpolation is atomized and its items are joined with one space.
/// </summary>
internal static class StringConstructorScanner
{
    private const string Open = "``[";
    private const string Close = "]``";

    /// <summary>Gets a value indicating that a string constructor starts at the position.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="position">The position of the first back-tick.</param>
    /// <returns><see langword="true"/> for <c>``[</c>.</returns>
    public static bool StartsConstructor(ReadOnlySpan<char> text, int position) =>
        text.Slice(position).StartsWith(Open.AsSpan(), StringComparison.Ordinal);

    /// <summary>Reads a string constructor and moves the position behind it.</summary>
    /// <param name="parser">The parser; it reads the interpolations.</param>
    /// <param name="position">The position of the first back-tick; it moves behind the closing <c>]``</c>.</param>
    /// <returns>The constructor as a string template.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">The constructor or an interpolation is not closed or not valid (XPST0003).</exception>
    public static StringTemplateExpression Read(ref ExpressionParser parser, ref int position)
    {
        var start = position;
        var parts = new List<Expression>();
        var fixedText = new StringBuilder();
        var fixedStart = start + Open.Length;
        position = fixedStart;

        while (true)
        {
            var text = parser.Text;
            if (position >= text.Length)
            {
                throw DirectConstructorScanner.Syntax("The string constructor is not closed.", start);
            }

            var c = text[position];
            if (c == ']' && text.Slice(position).StartsWith(Close.AsSpan(), StringComparison.Ordinal))
            {
                break;
            }

            if (c == '`' && position + 1 < text.Length && text[position + 1] == '{')
            {
                AddFixed(parts, fixedText, fixedStart, position);
                var interpolation = ReadInterpolation(ref parser, position);
                if (interpolation.Expression is not null)
                {
                    parts.Add(interpolation.Expression);
                }

                position = interpolation.End;
                fixedStart = position;
                continue;
            }

            _ = fixedText.Append(c);
            position++;
        }

        AddFixed(parts, fixedText, fixedStart, position);
        position += Close.Length;
        return new StringTemplateExpression(new SourceSpan(start, position - start), parts);
    }

    // `{` Expr? `}``: the position of the opening back-tick goes in, the position behind the closing back-tick comes out.
    private static (Expression? Expression, int End) ReadInterpolation(ref ExpressionParser parser, int position)
    {
        parser.ResumeAt(position + 2);
        Expression? expression = null;
        if (parser.Current.Kind != XPathTokenKind.RightBrace)
        {
            expression = parser.ParseNestedExpr();
        }

        if (parser.Current.Kind != XPathTokenKind.RightBrace)
        {
            throw parser.Failure();
        }

        var close = parser.Current.Span.Offset;
        var text = parser.Text;
        if (close + 1 >= text.Length || text[close + 1] != '`')
        {
            throw DirectConstructorScanner.Syntax("The interpolation of the string constructor is not closed.", close);
        }

        return (expression, close + 2);
    }

    private static void AddFixed(List<Expression> parts, StringBuilder fixedText, int start, int end)
    {
        if (fixedText.Length == 0)
        {
            return;
        }

        parts.Add(new StringLiteral(new SourceSpan(start, end - start), fixedText.ToString()));
        _ = fixedText.Clear();
    }
}
