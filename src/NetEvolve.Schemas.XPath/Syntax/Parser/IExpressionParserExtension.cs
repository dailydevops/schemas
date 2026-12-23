namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The seam through which a host language front end, a package with <c>InternalsVisibleTo</c>, extends the XPath
/// grammar without the XPath package knowing any of its types.
/// </summary>
/// <remarks>
/// <para>
/// A handler is called with the current token and decides whether it starts a construct of the host. It returns
/// <see langword="false"/> without consuming a token when it does not; the parser then continues as plain XPath. When
/// it returns <see langword="true"/> it has consumed the construct, through the members of
/// <see cref="ExpressionParser"/> that are meant for hosts, and hands back the node. Nested expressions are parsed with
/// <see cref="ExpressionParser.ParseNestedExprSingle"/>, so the nesting bound and the XPST0003 diagnostics apply to
/// them unchanged.
/// </para>
/// <para>
/// Limitation: a handler for a token that XPath already reads as a keyword (<see langword="for"/>, <see langword="let"/>, <c>some</c>,
/// <c>every</c>, <see langword="if"/>) must use <see cref="TryParseExprSingle"/>; the primary handler sees the token only where
/// XPath expects a primary expression or a step.
/// </para>
/// </remarks>
internal interface IExpressionParserExtension
{
    /// <summary>Tries to parse an <c>ExprSingle</c> that starts with a keyword of the host language.</summary>
    /// <param name="parser">The parser, positioned at the first token of the <c>ExprSingle</c>.</param>
    /// <param name="expression">The node when the handler took the construct.</param>
    /// <returns><see langword="true"/> when the handler consumed the construct.</returns>
    bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression);

    /// <summary>Tries to parse a primary expression of the host language.</summary>
    /// <param name="parser">The parser, positioned at the first token of the primary expression.</param>
    /// <param name="expression">The node when the handler took the construct.</param>
    /// <returns><see langword="true"/> when the handler consumed the construct.</returns>
    bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression);
}
