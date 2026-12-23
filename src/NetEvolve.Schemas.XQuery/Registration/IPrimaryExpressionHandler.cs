namespace NetEvolve.Schemas.XQuery.Registration;

using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Parses a primary expression of XQuery, such as a direct constructor; a feature registers one in <see cref="XQueryExtensions.PrimaryExpressionHandlers"/>.</summary>
/// <remarks>The contract is the one of <see cref="IExpressionParserExtension.TryParsePrimary"/>: decline without consuming a token, or consume the construct.</remarks>
internal interface IPrimaryExpressionHandler
{
    /// <summary>Tries to parse a primary expression at the current token.</summary>
    /// <param name="parser">The parser.</param>
    /// <param name="expression">The node when the handler took the construct.</param>
    /// <returns><see langword="true"/> when the handler consumed the construct.</returns>
    bool TryParse(ref ExpressionParser parser, out Expression? expression);
}
