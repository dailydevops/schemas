#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Flwor.While;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the <see langword="while"/> clause (XQuery 4.0, "While Clause"): its module initializer stages the parser of the clause for the XQuery 4.0 level, so below it the word is
/// not a clause and the query is a syntax error. The FLWOR parser and the lowering of the clauses are those of the core; the clause is one more class there.
/// </summary>
/// <remarks>As in the <see langword="where"/> clause, the keyword is matched by its text where a clause may start, so <see langword="while"/> stays a name elsewhere.</remarks>
internal static class WhileRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new WhileClauseParser(), 7, XQueryVersion.V40)
        );
#pragma warning restore CA2255

    // WhileClause ::= "while" ExprSingle
    private sealed class WhileClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            // The registry hands every level above 1.0 the same parsers, so the parser itself declines below 4.0.
            if (LanguageLevel.Of(parser.Version) < XQueryVersion.V40 || !FlworRegistration.IsWord(ref parser, "while"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "while");
            var condition = parser.ParseNestedExprSingle();
            clause = new WhileClause(parser.SpanFrom(start), condition);
            return true;
        }
    }
}
