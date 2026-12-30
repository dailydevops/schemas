namespace NetEvolve.Schemas.XQuery.Flwor.Trace;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the <c>trace</c> clause (XQuery 4.0, "Trace Clause"): its module initializer stages the parser of the clause for the XQuery 4.0 level, so below it the word is not a clause
/// and the query is a syntax error. The FLWOR parser and the lowering of the clauses are those of the core; the clause is one more class there, and it cannot start a FLWOR expression.
/// </summary>
/// <remarks>As in the <see langword="where"/> clause, the keyword is matched by its text where a clause may start, so <c>trace</c> stays a name elsewhere.</remarks>
internal static class TraceRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new TraceClauseParser(), 8, XQueryVersion.V40)
        );
#pragma warning restore CA2255

    // TraceClause ::= "trace" ExprSingle
    private sealed class TraceClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            // The registry hands every level above 1.0 the same parsers, so the parser itself declines below 4.0.
            if (LanguageLevel.Of(parser.Version) < XQueryVersion.V40 || !FlworRegistration.IsWord(ref parser, "trace"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "trace");
            var value = parser.ParseNestedExprSingle();
            clause = new TraceClause(parser.SpanFrom(start), value);
            return true;
        }
    }
}
