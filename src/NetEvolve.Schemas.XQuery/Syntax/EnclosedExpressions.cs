namespace NetEvolve.Schemas.XQuery.Syntax;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Reads the expression of an enclosed expression, <c>"{" Expr "}"</c> up to 3.0 and <c>"{" Expr? "}"</c> from 3.1 on (appendix A.1 of XQuery 3.1):
/// where the grammar of the level allows it, empty braces are the empty sequence.
/// </summary>
internal static class EnclosedExpressions
{
    /// <summary>Tells whether the empty enclosed expression is allowed at the level of the parser and the parser stands on the closing brace.</summary>
    /// <param name="parser">The parser, standing on the first token behind the opening brace.</param>
    /// <returns><see langword="true"/> when the level is 3.1 or later and the token is <c>}</c>.</returns>
    internal static bool IsEmpty(ref ExpressionParser parser)
    {
        if (parser.Version < XPathVersion.V31)
        {
            return false;
        }

        var offset = parser.Current.Span.Offset;
        return parser.Current.Span.Length == 1 && offset < parser.Text.Length && parser.Text[offset] == '}';
    }

    /// <summary>Reads the expression of an enclosed expression whose opening brace is behind the parser.</summary>
    /// <param name="parser">The parser, standing on the first token behind the opening brace.</param>
    /// <param name="start">The offset of the opening brace, which starts the location of an empty body.</param>
    /// <returns>The expression; the empty sequence (<c>()</c>) for empty braces from 3.1 on.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException"><c>XPST0003</c>: the braces are empty and the level reads a mandatory expression.</exception>
    internal static Expression Parse(ref ExpressionParser parser, int start) =>
        IsEmpty(ref parser) ? new ParenthesizedExpression(parser.SpanFrom(start), null) : parser.ParseNestedExpr();
}
