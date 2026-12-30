namespace NetEvolve.Schemas.XQuery.Flow.Switch;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the switch expression (XQuery 3.0, section 3.16): its module initializer stages the handler that reads
/// <c>switch (E) (case O+ return R)+ default return R</c> from XQuery 3.0 on, and the lowering. From XQuery 4.0 on it also reads the braced form
/// <c>switch (E?) { (case O+ return R)+ (default return R)? }</c>, an omitted comparand, and a case operand that is an expression with several items.
/// </summary>
/// <remarks>
/// The keywords are names for the lexer, so the parser matches them by their text and restarts the lexer behind each one, which also puts it in
/// the state of the start of an operand. <see langword="switch"/> is a reserved function name, so it is a keyword whenever a parenthesis follows.
/// </remarks>
internal static class SwitchRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.ExprSingleHandlers.Stage(static builder =>
            builder.Add(new SwitchHandler(), since: XQueryVersion.V30)
        );
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register));
    }
#pragma warning restore CA2255

    private static void Register(LoweringRegistry registry) =>
        registry.Register<SwitchExpression>(static (node, context) => Lower(node, context));

    private static SwitchNode Lower(SwitchExpression node, LoweringContext context)
    {
        var operand = node.Operand is null ? null : context.Lower(node.Operand);
        var clauses = new SwitchNode.Clause[node.Clauses.Count];
        for (var i = 0; i < clauses.Length; i++)
        {
            var clause = node.Clauses[i];
            var operands = new ExecutableNode[clause.Operands.Count];
            var locations = new SourceSpan[operands.Length];
            for (var j = 0; j < operands.Length; j++)
            {
                operands[j] = context.Lower(clause.Operands[j]);
                locations[j] = clause.Operands[j].Location;
            }

            clauses[i] = new SwitchNode.Clause(operands, locations, context.Lower(clause.Result));
        }

        return new SwitchNode(
            operand,
            node.Operand?.Location ?? node.Location,
            clauses,
            node.DefaultResult is null ? null : context.Lower(node.DefaultResult),
            node.SequenceOperands
        );
    }

    private static bool IsWord(ref ExpressionParser parser, string word) =>
        parser.TextOf(parser.Current).SequenceEqual(word.AsSpan());

    private static bool TakeWord(ref ExpressionParser parser, string word)
    {
        if (!IsWord(ref parser, word))
        {
            return false;
        }

        parser.ResumeAt(parser.Current.Span.End);
        return true;
    }

    // `switch` is a keyword only when a parenthesis follows; the lookahead runs on a copy.
    private static bool StartsSwitch(ref ExpressionParser parser)
    {
        if (!IsWord(ref parser, "switch"))
        {
            return false;
        }

        var probe = parser;
        _ = probe.Advance();
        return probe.Current.Kind == XPathTokenKind.LeftParen;
    }

    private sealed class SwitchHandler : IExprSingleHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (!StartsSwitch(ref parser))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "switch");
            var version40 = parser.Version >= XPathVersion.V40;
            parser.Expect(XPathTokenKind.LeftParen);

            // XQuery 4.0: the comparand may be omitted.
            var operand =
                version40 && parser.Current.Kind == XPathTokenKind.RightParen ? null : parser.ParseNestedExpr();
            parser.Expect(XPathTokenKind.RightParen);

            // XQuery 4.0: the clauses may be enclosed in curly brackets.
            var braced = version40 && parser.Current.Kind == XPathTokenKind.LeftBrace;
            if (braced)
            {
                parser.Expect(XPathTokenKind.LeftBrace);
            }

            var clauses = new List<SwitchClause>();
            while (IsWord(ref parser, "case"))
            {
                var clauseStart = parser.Current.Span.Offset;
                var operands = new List<Expression>();
                while (TakeWord(ref parser, "case"))
                {
                    // XQuery 4.0: a case operand is an Expr, so its items are compared one by one.
                    operands.Add(version40 ? parser.ParseNestedExpr() : parser.ParseNestedExprSingle());
                }

                if (!TakeWord(ref parser, "return"))
                {
                    throw parser.Failure();
                }

                var result = parser.ParseNestedExprSingle();
                clauses.Add(new SwitchClause(parser.SpanFrom(clauseStart), operands, result));
            }

            if (clauses.Count == 0)
            {
                throw parser.Failure();
            }

            // The default clause is optional only inside curly brackets.
            Expression? defaultResult = null;
            if (!braced || IsWord(ref parser, "default"))
            {
                if (!TakeWord(ref parser, "default") || !TakeWord(ref parser, "return"))
                {
                    throw parser.Failure();
                }

                defaultResult = parser.ParseNestedExprSingle();
            }

            if (braced)
            {
                parser.Expect(XPathTokenKind.RightBrace);
            }

            expression = new SwitchExpression(parser.SpanFrom(start), operand, clauses, defaultResult, version40);
            return true;
        }
    }
}
