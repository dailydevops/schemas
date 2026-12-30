namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the FLWOR expression (XQuery 1.0, section 3.8): its module initializer stages the handler that reads
/// <c>(for | let)+ where? order by? return</c> under XQuery 1.0 and an initial <see langword="for"/> or <see langword="let"/> clause followed by any number of clauses in any order under
/// XQuery 3.0 (section 3.12), the parsers of the clauses, and the lowering. A later clause (<c>order by</c>, <c>count</c>) registers a parser of its own.
/// </summary>
/// <remarks>
/// The XPath 2.0 lexer does not know the keywords of a FLWOR expression: after an operand <see langword="for"/>, <see langword="let"/>, <see langword="where"/>, <see langword="as"/>, and <c>at</c> are
/// names, <c>:=</c> is a lexical error that is only reported when the parser consumes it, and the word after an occurrence indicator is lexed as a
/// name. The parsers therefore match the keywords by their text and restart the lexer behind each one, as a host language does for a mode of its own.
/// </remarks>
internal static class FlworRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.ExprSingleHandlers.Stage(static builder => builder.Add(new FlworHandler()));
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
        {
            builder.Add(new ForClauseParser(), 0);
            builder.Add(new LetClauseParser(), 1);
            builder.Add(new WhereClauseParser(), 2);
        });
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(FlworLowering.Register));
    }
#pragma warning restore CA2255

    // Whether the current token is the given word; a keyword is a word, so a literal, a name with a prefix, or a variable never matches.
    internal static bool IsWord(ref ExpressionParser parser, string word) =>
        parser.TextOf(parser.Current).SequenceEqual(word.AsSpan());

    // Consumes the word and restarts the lexer behind it in the state of the start of an operand, which is what follows a keyword.
    internal static bool TakeWord(ref ExpressionParser parser, string word)
    {
        if (!IsWord(ref parser, word))
        {
            return false;
        }

        parser.ResumeAt(parser.Current.Span.End);
        return true;
    }

    // Whether the keyword at the current token is followed by `$`; the lookahead runs on a copy, so comments are skipped as the lexer does.
    internal static bool FollowedByDollar(ref ExpressionParser parser)
    {
        var probe = parser;
        _ = probe.Advance();
        return probe.Current.Kind == XPathTokenKind.Dollar;
    }

    private static bool StartsClause(ref ExpressionParser parser, string word) =>
        IsWord(ref parser, word) && FollowedByDollar(ref parser);

    // XQuery 3.0 (section 3.10.4): `for` followed by `tumbling window` or `sliding window` starts a window clause, the only form of `for` that has no `$` behind it.
    internal static bool StartsWindowClause(ref ExpressionParser parser)
    {
        if (LanguageLevel.Of(parser.Version) < XQueryVersion.V30 || !IsWord(ref parser, "for"))
        {
            return false;
        }

        var probe = parser;
        _ = probe.Advance();
        if (!IsWord(ref probe, "tumbling") && !IsWord(ref probe, "sliding"))
        {
            return false;
        }

        _ = probe.Advance();
        return IsWord(ref probe, "window");
    }

    // `:=` is not a token of XPath 2.0: it arrives as an error token at the colon, and the equal sign follows it in the text.
    internal static bool TakeAssign(ref ExpressionParser parser)
    {
        var token = parser.Current;
        var offset = token.Span.Offset;
        if (
            token.Kind is not (XPathTokenKind.Error or XPathTokenKind.ColonEqual)
            || offset + 1 >= parser.Text.Length
            || parser.Text[offset] != ':'
            || parser.Text[offset + 1] != '='
        )
        {
            return false;
        }

        parser.ResumeAt(offset + 2);
        return true;
    }

    // `$` VarName ("as" SequenceType)?
    private static void ReadVariable(ref ExpressionParser parser, out QualifiedName name, out SequenceType? type)
    {
        parser.Expect(XPathTokenKind.Dollar);
        name = parser.ParseVariableNameHost();
        type = null;
        if (TakeWord(ref parser, "as"))
        {
            type = parser.ParseSequenceTypeHost();
        }
    }

    private sealed class FlworHandler : IExprSingleHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (
                !StartsClause(ref parser, "for")
                && !StartsClause(ref parser, "let")
                && !StartsWindowClause(ref parser)
                && !Members.MembersRegistration.StartsStructuredFor(ref parser)
            )
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            var clauses = new List<FlworCoreClause>();
            var rank = FlworCoreClause.BindingRank;

            // XQuery 3.0 takes the clauses after the initial one in any order and any number; XQuery 1.0 keeps the fixed order.
            var fixedOrder = LanguageLevel.Of(parser.Version) < XQueryVersion.V30;
            while (TryClause(ref parser, out var clause))
            {
                if (fixedOrder && (clause.Rank < rank || (clause.Rank == rank && rank != FlworCoreClause.BindingRank)))
                {
                    throw XQueryErrors.CreateException(
                        XQueryErrorCodes.Syntax,
                        "The clauses of a FLWOR expression come in the order for and let, where, and order by, and where and order by occur once.",
                        clause.Location.Offset,
                        clause.Location.Length
                    );
                }

                rank = clause.Rank;
                clauses.Add(clause);
            }

            if (!TakeWord(ref parser, "return"))
            {
                throw parser.Failure();
            }

            var result = parser.ParseNestedExprSingle();
            expression = new FlworExpression(parser.SpanFrom(start), clauses, result);
            return true;
        }

        private static bool TryClause(ref ExpressionParser parser, out FlworCoreClause clause)
        {
            foreach (var clauseParser in XQueryExtensions.FlworClauseParsers.For(LanguageLevel.Of(parser.Version)))
            {
                if (clauseParser.TryParse(ref parser, out var parsed))
                {
                    clause = (FlworCoreClause)parsed!;
                    return true;
                }
            }

            clause = null!;
            return false;
        }
    }

    // ForClause ::= "for" "$" VarName TypeDeclaration? PositionalVar? "in" ExprSingle ("," "$" VarName TypeDeclaration? PositionalVar? "in" ExprSingle)*
    private sealed class ForClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!StartsClause(ref parser, "for"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "for");
            var bindings = new List<VariableBinding>();
            var allowingEmpty = new List<bool>();
            do
            {
                var bindingStart = parser.Current.Span.Offset;
                ReadVariable(ref parser, out var name, out var type);

                // XQuery 3.0: AllowingEmpty ::= "allowing" "empty", between the type declaration and the positional variable.
                var empty = false;
                if (LanguageLevel.Of(parser.Version) >= XQueryVersion.V30 && TakeWord(ref parser, "allowing"))
                {
                    if (!TakeWord(ref parser, "empty"))
                    {
                        throw parser.Failure();
                    }

                    empty = true;
                }

                QualifiedName? position = null;
                if (TakeWord(ref parser, "at"))
                {
                    parser.Expect(XPathTokenKind.Dollar);
                    position = parser.ParseVariableNameHost();
                }

                if (!TakeWord(ref parser, "in"))
                {
                    throw parser.Failure();
                }

                var source = parser.ParseNestedExprSingle();
                bindings.Add(new VariableBinding(parser.SpanFrom(bindingStart), name, source, type, position));
                allowingEmpty.Add(empty);
            } while (TakeComma(ref parser));

            clause = new ForClause(parser.SpanFrom(start), bindings, allowingEmpty);
            return true;
        }
    }

    // LetClause ::= "let" "$" VarName TypeDeclaration? ":=" ExprSingle ("," "$" VarName TypeDeclaration? ":=" ExprSingle)*
    private sealed class LetClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!StartsClause(ref parser, "let"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "let");
            var bindings = new List<VariableBinding>();
            do
            {
                var bindingStart = parser.Current.Span.Offset;
                ReadVariable(ref parser, out var name, out var type);
                if (!TakeAssign(ref parser))
                {
                    throw parser.Failure();
                }

                var source = parser.ParseNestedExprSingle();
                bindings.Add(new VariableBinding(parser.SpanFrom(bindingStart), name, source, type));
            } while (TakeComma(ref parser));

            clause = new LetClause(parser.SpanFrom(start), bindings);
            return true;
        }
    }

    // WhereClause ::= "where" ExprSingle
    private sealed class WhereClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (!IsWord(ref parser, "where"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "where");
            var condition = parser.ParseNestedExprSingle();
            clause = new WhereClause(parser.SpanFrom(start), condition);
            return true;
        }
    }

    // After a binding: a comma continues the clause, and a `$` must follow it.
    internal static bool TakeComma(ref ExpressionParser parser)
    {
        if (parser.Current.Kind != XPathTokenKind.Comma)
        {
            return false;
        }

        _ = parser.Advance();
        return true;
    }
}
