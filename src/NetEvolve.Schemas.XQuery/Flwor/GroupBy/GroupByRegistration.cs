namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the <c>group by</c> clause (XQuery 3.0, section 3.12.4): its module initializer stages the parser of the clause for the XQuery 3.0 level. The
/// FLWOR parser and the lowering of the clauses are those of the core; the clause is one more class there.
/// </summary>
/// <remarks>As in the other clauses, the keywords are matched by their text, and <see langword="group"/> only when <see langword="by"/> follows, so it stays a name elsewhere.</remarks>
internal static class GroupByRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new GroupByClauseParser(), 5, XQueryVersion.V30)
        );
#pragma warning restore CA2255

    // GroupByClause ::= "group" "by" GroupingSpecList
    private sealed class GroupByClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!FlworRegistration.IsWord(ref parser, "group"))
            {
                return false;
            }

            var probe = parser;
            _ = probe.Advance();
            if (!FlworRegistration.IsWord(ref probe, "by"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "group");
            _ = FlworRegistration.TakeWord(ref parser, "by");
            var specs = new List<GroupingSpec>();
            do
            {
                specs.Add(ReadSpec(ref parser));
            } while (FlworRegistration.TakeComma(ref parser));

            clause = new GroupByClause(parser.SpanFrom(start), specs);
            return true;
        }

        // GroupingSpec ::= "$" VarName (TypeDeclaration? ":=" ExprSingle)? ("collation" URILiteral)?
        private static GroupingSpec ReadSpec(ref ExpressionParser parser)
        {
            var start = parser.Current.Span.Offset;
            parser.Expect(XPathTokenKind.Dollar);
            var name = parser.ParseVariableNameHost();
            SequenceType? type = null;
            var bindsKey = false;
            if (FlworRegistration.TakeWord(ref parser, "as"))
            {
                type = parser.ParseSequenceTypeHost();
                if (!FlworRegistration.TakeAssign(ref parser))
                {
                    throw parser.Failure();
                }

                bindsKey = true;
            }
            else if (FlworRegistration.TakeAssign(ref parser))
            {
                bindsKey = true;
            }

            var key = bindsKey ? parser.ParseNestedExprSingle() : new VariableReference(name.Location, name);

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

            return new GroupingSpec(parser.SpanFrom(start), name, type, key, bindsKey, collation);
        }
    }
}
