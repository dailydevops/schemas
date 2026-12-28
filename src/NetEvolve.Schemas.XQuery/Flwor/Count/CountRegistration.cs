namespace NetEvolve.Schemas.XQuery.Flwor.Count;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the <c>count</c> clause (XQuery 3.0, section 3.12.5): its module initializer stages the parser of the clause for the XQuery 3.0 level. The FLWOR
/// parser and the lowering of the clauses are those of the core; the clause is one more class there.
/// </summary>
/// <remarks>As in the core clauses, the keyword is matched by its text, and only when a <c>$</c> follows, so <c>count</c> stays a name elsewhere.</remarks>
internal static class CountRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new CountClauseParser(), 4, XQueryVersion.V30)
        );
#pragma warning restore CA2255

    // CountClause ::= "count" "$" VarName
    private sealed class CountClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!FlworRegistration.IsWord(ref parser, "count") || !FlworRegistration.FollowedByDollar(ref parser))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "count");
            parser.Expect(XPathTokenKind.Dollar);
            var name = parser.ParseVariableNameHost();
            clause = new CountClause(parser.SpanFrom(start), name);
            return true;
        }
    }
}
