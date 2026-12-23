namespace NetEvolve.Schemas.XQuery.Syntax.StringLiterals;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the string literals of XQuery: its module initializer stages a primary expression handler that reads a literal with
/// the references of XQuery 1.0, section 3.1.1, where the XPath parser reads only doubled quotes.
/// </summary>
internal static class StringLiteralRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new StringLiteralHandler()));
#pragma warning restore CA2255

    private sealed class StringLiteralHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            var token = parser.Current;
            if (token.Kind != XPathTokenKind.StringLiteral)
            {
                expression = null;
                return false;
            }

            var value = XQueryStringLiterals.Decode(parser.TextOf(token), token.Span.Offset);
            _ = parser.Advance();
            expression = new StringLiteral(token.Span, value);
            return true;
        }
    }
}
