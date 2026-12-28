namespace NetEvolve.Schemas.XQuery.Syntax;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The extension of the XPath parser for XQuery: it asks the registered handlers, in order, and the first that takes the construct wins.</summary>
internal sealed class XQueryParserExtension : IExpressionParserExtension, IRejectsNamespaceAxis, IDecodesStringLiterals
{
    private readonly IReadOnlyList<IExprSingleHandler> _exprSingleHandlers = XQueryExtensions.ExprSingleHandlers.Items;
    private readonly IReadOnlyList<IPrimaryExpressionHandler> _primaryHandlers = XQueryExtensions
        .PrimaryExpressionHandlers
        .Items;

    /// <inheritdoc/>
    public string DecodeStringLiteral(ReadOnlySpan<char> literal, int offset) =>
        XQueryStringLiterals.Decode(literal, offset);

    /// <inheritdoc/>
    public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
    {
        foreach (var handler in _exprSingleHandlers)
        {
            if (handler.TryParse(ref parser, out expression))
            {
                return true;
            }
        }

        expression = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
    {
        foreach (var handler in _primaryHandlers)
        {
            if (handler.TryParse(ref parser, out expression))
            {
                return true;
            }
        }

        expression = null;
        return false;
    }
}
