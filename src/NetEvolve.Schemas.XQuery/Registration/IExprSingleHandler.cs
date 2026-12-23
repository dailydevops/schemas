namespace NetEvolve.Schemas.XQuery.Registration;

using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Parses an <c>ExprSingle</c> that starts with a keyword of XQuery, such as a FLWOR expression; a feature registers one in <see cref="XQueryExtensions.ExprSingleHandlers"/>.</summary>
/// <remarks>The contract is the one of <see cref="IExpressionParserExtension.TryParseExprSingle"/>: decline without consuming a token, or consume the construct.</remarks>
internal interface IExprSingleHandler
{
    /// <summary>Tries to parse an <c>ExprSingle</c> at the current token.</summary>
    /// <param name="parser">The parser.</param>
    /// <param name="expression">The node when the handler took the construct.</param>
    /// <returns><see langword="true"/> when the handler consumed the construct.</returns>
    bool TryParse(ref ExpressionParser parser, out Expression? expression);
}
