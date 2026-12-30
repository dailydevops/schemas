namespace NetEvolve.Schemas.XQuery.Flwor.Window;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the window clause (XQuery 3.0, section 3.10.4): its module initializer stages the parser of the clause for the XQuery 3.0 level. The FLWOR parser and the lowering
/// of the clauses are those of the core, which also lets a FLWOR expression start with the clause (<see cref="FlworRegistration.StartsWindowClause"/>); the clause is one more class there.
/// </summary>
/// <remarks>As in the other clauses, the keywords are matched by their text, and <c>tumbling</c> and <c>sliding</c> only after <see langword="for"/> and before <c>window</c>, so they stay names elsewhere.</remarks>
internal static class WindowRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new WindowClauseParser(), 6, XQueryVersion.V30)
        );
#pragma warning restore CA2255

    // WindowClause ::= "for" (TumblingWindowClause | SlidingWindowClause)
    // TumblingWindowClause ::= "tumbling" "window" "$" VarName TypeDeclaration? "in" ExprSingle WindowStartCondition WindowEndCondition?
    // SlidingWindowClause ::= "sliding" "window" "$" VarName TypeDeclaration? "in" ExprSingle WindowStartCondition WindowEndCondition
    // XQuery 4.0: the start condition is optional in both, and the "when" of a condition is optional; what is absent is true() and an absent start condition binds no variables.
    private sealed class WindowClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!FlworRegistration.StartsWindowClause(ref parser))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "for");
            var sliding = FlworRegistration.IsWord(ref parser, "sliding");
            _ = FlworRegistration.TakeWord(ref parser, sliding ? "sliding" : "tumbling");
            _ = FlworRegistration.TakeWord(ref parser, "window");
            parser.Expect(XPathTokenKind.Dollar);
            var name = parser.ParseVariableNameHost();
            SequenceType? type = null;
            if (FlworRegistration.TakeWord(ref parser, "as"))
            {
                type = parser.ParseSequenceTypeHost();
            }

            if (!FlworRegistration.TakeWord(ref parser, "in"))
            {
                throw parser.Failure();
            }

            var source = parser.ParseNestedExprSingle();
            var optional = LanguageLevel.Of(parser.Version) >= XQueryVersion.V40;
            WindowCondition startCondition;
            if (FlworRegistration.TakeWord(ref parser, "start"))
            {
                startCondition = ReadCondition(ref parser, optional);
            }
            else if (optional)
            {
                startCondition = new WindowCondition(null, null, null, null, null);
            }
            else
            {
                throw parser.Failure();
            }

            WindowCondition? endCondition = null;
            var only = FlworRegistration.TakeWord(ref parser, "only");
            if (FlworRegistration.TakeWord(ref parser, "end"))
            {
                endCondition = ReadCondition(ref parser, optional);
            }
            else if (only || sliding)
            {
                throw parser.Failure();
            }

            clause = new WindowClause(
                parser.SpanFrom(start),
                sliding,
                name,
                type,
                source,
                startCondition,
                endCondition,
                only
            );
            return true;
        }

        // WindowVars ("when" ExprSingle)?, after the keyword start or end; the "when" is optional from XQuery 4.0 on.
        // WindowVars ::= ("$" CurrentItem)? PositionalVar? ("previous" "$" PreviousItem)? ("next" "$" NextItem)?
        private static WindowCondition ReadCondition(ref ExpressionParser parser, bool optionalWhen)
        {
            QualifiedName? current = null;
            if (parser.Current.Kind == XPathTokenKind.Dollar)
            {
                _ = parser.Advance();
                current = parser.ParseVariableNameHost();
            }

            QualifiedName? position = null;
            if (FlworRegistration.TakeWord(ref parser, "at"))
            {
                parser.Expect(XPathTokenKind.Dollar);
                position = parser.ParseVariableNameHost();
            }

            QualifiedName? previous = null;
            if (FlworRegistration.TakeWord(ref parser, "previous"))
            {
                parser.Expect(XPathTokenKind.Dollar);
                previous = parser.ParseVariableNameHost();
            }

            QualifiedName? next = null;
            if (FlworRegistration.TakeWord(ref parser, "next"))
            {
                parser.Expect(XPathTokenKind.Dollar);
                next = parser.ParseVariableNameHost();
            }

            if (FlworRegistration.TakeWord(ref parser, "when"))
            {
                return new WindowCondition(current, position, previous, next, parser.ParseNestedExprSingle());
            }

            return optionalWhen ? new WindowCondition(current, position, previous, next, null) : throw parser.Failure();
        }
    }
}
