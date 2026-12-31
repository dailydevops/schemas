namespace NetEvolve.Schemas.XQuery.Flow.Typeswitch;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the typeswitch expression (XQuery 1.0, section 3.12.2): its module initializer stages the handler that reads
/// <c>typeswitch (E) case ($v as)? T return R+ default $d? return R</c> and the lowering. From XQuery 4.0 on it also reads the braced form
/// <c>typeswitch (E) { case ($v as)? T return R+ (default $d? return R)? }</c> and a union <c>T1 | T2</c> of types in a case clause.
/// </summary>
/// <remarks>
/// The XPath 2.0 lexer does not know the keywords: they are names, so the parser matches them by their text and restarts the lexer behind each one,
/// which is also what puts it in the state of the start of an operand for the variable or the type that follows.
/// </remarks>
internal static class TypeswitchRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.ExprSingleHandlers.Stage(static builder => builder.Add(new TypeswitchHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register));
    }
#pragma warning restore CA2255

    private static void Register(LoweringRegistry registry) =>
        registry.Register<TypeswitchExpression>(static (node, context) => Lower(node, context));

    // Every return expression is lowered with the variable of its own clause in scope and no other, so a variable is invisible in the other clauses.
    private static TypeswitchNode Lower(TypeswitchExpression node, LoweringContext context)
    {
        var operand = context.Lower(node.Operand);
        var cases = new TypeswitchNode.Branch[node.Cases.Count];
        for (var i = 0; i < cases.Length; i++)
        {
            var clause = node.Cases[i];
            var types = new SequenceTypeMatcher[clause.Types.Count];
            for (var j = 0; j < types.Length; j++)
            {
                types[j] = SequenceTypeMatcher.Create(clause.Types[j], context.StaticContext);
            }

            cases[i] = LowerBranch(context, types, clause.Variable, clause.Result);
        }

        return new TypeswitchNode(
            operand,
            cases,
            node.DefaultResult is null ? null : LowerBranch(context, null, node.DefaultVariable, node.DefaultResult)
        );
    }

    private static TypeswitchNode.Branch LowerBranch(
        LoweringContext context,
        SequenceTypeMatcher[]? types,
        QualifiedName? variable,
        Expression result
    )
    {
        if (variable is null)
        {
            return new TypeswitchNode.Branch(types, null, context.Lower(result));
        }

        using var scope = context.DeclareVariable(variable);
        var name = context.ResolveVariable(variable);
        return new TypeswitchNode.Branch(types, name, context.Lower(result));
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

    // `typeswitch` is a keyword only when a parenthesis follows; the lookahead runs on a copy.
    private static bool StartsTypeswitch(ref ExpressionParser parser)
    {
        if (!IsWord(ref parser, "typeswitch"))
        {
            return false;
        }

        var probe = parser;
        _ = probe.Advance();
        return probe.Current.Kind == XPathTokenKind.LeftParen;
    }

    // ("$" VarName)?
    private static QualifiedName? ReadVariable(ref ExpressionParser parser)
    {
        if (parser.Current.Kind != XPathTokenKind.Dollar)
        {
            return null;
        }

        parser.Expect(XPathTokenKind.Dollar);
        return parser.ParseVariableNameHost();
    }

    private sealed class TypeswitchHandler : IExprSingleHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (!StartsTypeswitch(ref parser))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "typeswitch");
            var version40 = parser.Version >= XPathVersion.V40;
            parser.Expect(XPathTokenKind.LeftParen);
            var operand = parser.ParseNestedExpr();
            parser.Expect(XPathTokenKind.RightParen);

            // XQuery 4.0: the clauses may be enclosed in curly brackets.
            var braced = version40 && parser.Current.Kind == XPathTokenKind.LeftBrace;
            if (braced)
            {
                parser.Expect(XPathTokenKind.LeftBrace);
            }

            var cases = new List<TypeswitchCase>();
            while (IsWord(ref parser, "case"))
            {
                var caseStart = parser.Current.Span.Offset;
                _ = TakeWord(ref parser, "case");
                var variable = ReadVariable(ref parser);
                if (variable is not null && !TakeWord(ref parser, "as"))
                {
                    throw parser.Failure();
                }

                var types = new List<SequenceType> { parser.ParseSequenceTypeHost() };

                // XQuery 4.0: SequenceTypeUnion ::= SequenceType ("|" SequenceType)*
                while (parser.Version >= XPathVersion.V30 && parser.Current.Kind == XPathTokenKind.Pipe)
                {
                    parser.Expect(XPathTokenKind.Pipe);
                    types.Add(parser.ParseSequenceTypeHost());
                }

                if (!TakeWord(ref parser, "return"))
                {
                    throw parser.Failure();
                }

                var result = parser.ParseNestedExprSingle();
                cases.Add(new TypeswitchCase(parser.SpanFrom(caseStart), variable, types, result));
            }

            if (cases.Count == 0)
            {
                throw parser.Failure();
            }

            // The default clause is optional only inside curly brackets.
            QualifiedName? defaultVariable = null;
            Expression? defaultResult = null;
            if (!braced || IsWord(ref parser, "default"))
            {
                if (!TakeWord(ref parser, "default"))
                {
                    throw parser.Failure();
                }

                defaultVariable = ReadVariable(ref parser);
                if (!TakeWord(ref parser, "return"))
                {
                    throw parser.Failure();
                }

                defaultResult = parser.ParseNestedExprSingle();
            }

            if (braced)
            {
                parser.Expect(XPathTokenKind.RightBrace);
            }

            expression = new TypeswitchExpression(
                parser.SpanFrom(start),
                operand,
                cases,
                defaultVariable,
                defaultResult
            );
            return true;
        }
    }
}
