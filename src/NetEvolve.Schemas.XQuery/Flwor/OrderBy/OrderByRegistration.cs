namespace NetEvolve.Schemas.XQuery.Flwor.OrderBy;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the <c>order by</c> clause (XQuery 1.0, section 3.8.3): its module initializer stages the parser of the clause. The FLWOR
/// parser and the lowering of the clauses are those of the core; the clause is one more class there.
/// </summary>
/// <remarks>As in the core clauses, the keywords are matched by their text and the lexer restarts behind each one.</remarks>
internal static class OrderByRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder => builder.Add(new OrderByClauseParser(), 3));
#pragma warning restore CA2255

    // Whether the word after the current token is the given one; the lookahead runs on a copy.
    private static bool NextIs(ref ExpressionParser parser, string word)
    {
        var probe = parser;
        _ = probe.Advance();
        return FlworRegistration.IsWord(ref probe, word);
    }

    // OrderByClause ::= (("order" "by") | ("stable" "order" "by")) OrderSpecList
    private sealed class OrderByClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            var stable = FlworRegistration.IsWord(ref parser, "stable");
            if (stable)
            {
                if (!NextIs(ref parser, "order"))
                {
                    return false;
                }
            }
            else if (!FlworRegistration.IsWord(ref parser, "order") || !NextIs(ref parser, "by"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            if (stable)
            {
                _ = FlworRegistration.TakeWord(ref parser, "stable");
            }

            _ = FlworRegistration.TakeWord(ref parser, "order");
            if (!FlworRegistration.TakeWord(ref parser, "by"))
            {
                throw parser.Failure();
            }

            var specs = new List<OrderSpec>();
            do
            {
                specs.Add(ReadSpec(ref parser));
            } while (FlworRegistration.TakeComma(ref parser));

            clause = new OrderByClause(parser.SpanFrom(start), stable, specs);
            return true;
        }

        // OrderSpec ::= ExprSingle OrderModifier
        // OrderModifier ::= ("ascending" | "descending")? ("empty" ("greatest" | "least"))? ("collation" StringLiteral)?
        private static OrderSpec ReadSpec(ref ExpressionParser parser)
        {
            var start = parser.Current.Span.Offset;
            var key = parser.ParseNestedExprSingle();
            var descending = false;
            if (FlworRegistration.TakeWord(ref parser, "descending"))
            {
                descending = true;
            }
            else
            {
                _ = FlworRegistration.TakeWord(ref parser, "ascending");
            }

            bool? emptyGreatest = null;
            if (FlworRegistration.TakeWord(ref parser, "empty"))
            {
                if (FlworRegistration.TakeWord(ref parser, "greatest"))
                {
                    emptyGreatest = true;
                }
                else if (FlworRegistration.TakeWord(ref parser, "least"))
                {
                    emptyGreatest = false;
                }
                else
                {
                    throw parser.Failure();
                }
            }

            string? collation = null;
            if (FlworRegistration.TakeWord(ref parser, "collation"))
            {
                var token = parser.Current;
                if (token.Kind != XPathTokenKind.StringLiteral)
                {
                    throw parser.Failure();
                }

                collation = XQueryStringLiterals.Decode(parser.TextOf(token), token.Span.Offset);
                _ = parser.Advance();
            }

            return new OrderSpec(parser.SpanFrom(start), key, descending, emptyGreatest, collation);
        }
    }
}
