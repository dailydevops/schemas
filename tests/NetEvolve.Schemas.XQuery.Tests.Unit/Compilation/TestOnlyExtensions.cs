namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The test-only registrations of the three extension kinds, staged the way a feature file does, through the registries. They
/// react to names no other test uses: <c>declare xqtest-marker "text";</c>, <c>xqtest-primary()</c>, and <c>xqtest-keyword E</c>.
/// </summary>
internal static class TestOnlyExtensions
{
    private static int _prologCalls;
    private static int _primaryCalls;
    private static int _exprSingleCalls;

    [ThreadStatic]
    private static int s_countedEvaluations;

    /// <summary>Gets the number of evaluations of <c>xqtest-counted()</c> on the current thread; an evaluation runs on the thread of the test.</summary>
    public static int CountedEvaluations => s_countedEvaluations;

    public static int PrologCalls => Volatile.Read(ref _prologCalls);

    public static int PrimaryCalls => Volatile.Read(ref _primaryCalls);

    public static int ExprSingleCalls => Volatile.Read(ref _exprSingleCalls);

    // An assembly hook stages them before the first test: the module initializer attribute of the test target frameworks is ambiguous with the polyfills of the friend assemblies.
    [Before(HookType.Assembly)]
    public static void Stage()
    {
        XQueryExtensions.PrologDeclarationParsers.Stage(builder => builder.Add(new MarkerParser()));
        XQueryExtensions.PrimaryExpressionHandlers.Stage(builder => builder.Add(new PrimaryHandler()));
        XQueryExtensions.ExprSingleHandlers.Stage(builder => builder.Add(new KeywordHandler()));
        XQueryExtensions.Lowerings.Stage(builder =>
            builder.Add(registry =>
            {
                registry.Register<TestPrimaryExpression>(
                    static (node, _) => node.Counted ? new CountingNode() : new ConstantNode("from the test primary")
                );
                registry.Register<TestKeywordExpression>(static (node, context) => context.Lower(node.Operand));
            })
        );
    }

    internal sealed class TestMarkerDeclaration(SourceSpan location, string text) : PrologDeclaration(location)
    {
        public string Text { get; } = text;
    }

    internal sealed class TestPrimaryExpression(SourceSpan location, bool counted = false) : Expression(location)
    {
        public bool Counted { get; } = counted;

        public override IReadOnlyList<SyntaxNode> Children => [];

        public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

        public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
            where TResult : default => visitor.VisitExtension(this);
    }

    internal sealed class TestKeywordExpression(SourceSpan location, Expression operand) : Expression(location)
    {
        public Expression Operand { get; } = operand;

        public override IReadOnlyList<SyntaxNode> Children => [Operand];

        public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

        public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
            where TResult : default => visitor.VisitExtension(this);
    }

    private sealed class ConstantNode(string value) : ExecutableNode
    {
        public override XdmSequence Evaluate(XPathEvaluationContext context) =>
            XdmSequence.Create(XdmItem.FromString(value));
    }

    private sealed class CountingNode : ExecutableNode
    {
        public override XdmSequence Evaluate(XPathEvaluationContext context)
        {
            s_countedEvaluations++;
            return XdmSequence.Create(XdmItem.FromString("counted"));
        }
    }

    private sealed class MarkerParser : IPrologDeclarationParser
    {
        public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
        {
            _ = Interlocked.Increment(ref _prologCalls);
            declaration = null;
            var start = cursor.Position;
            if (!cursor.TryReadWord("declare") || !cursor.TryReadWord("xqtest-marker"))
            {
                return false;
            }

            var text = cursor.ReadStringLiteral();
            cursor.ExpectSeparator();
            declaration = new TestMarkerDeclaration(new SourceSpan(start, cursor.Position - start), text);
            return true;
        }
    }

    private sealed class PrimaryHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            _ = Interlocked.Increment(ref _primaryCalls);
            expression = null;
            var token = parser.Current;
            if (token.Kind != XPathTokenKind.Name)
            {
                return false;
            }

            var counted = parser.TextOf(token).SequenceEqual("xqtest-counted");
            if (!counted && !parser.TextOf(token).SequenceEqual("xqtest-primary"))
            {
                return false;
            }

            _ = parser.Advance();
            parser.Expect(XPathTokenKind.LeftParen);
            parser.Expect(XPathTokenKind.RightParen);
            expression = new TestPrimaryExpression(parser.SpanFrom(token.Span.Offset), counted);
            return true;
        }
    }

    private sealed class KeywordHandler : IExprSingleHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            _ = Interlocked.Increment(ref _exprSingleCalls);
            expression = null;
            var token = parser.Current;
            if (token.Kind != XPathTokenKind.Name || !parser.TextOf(token).SequenceEqual("xqtest-keyword"))
            {
                return false;
            }

            _ = parser.Advance();
            var operand = parser.ParseNestedExprSingle();
            expression = new TestKeywordExpression(parser.SpanFrom(token.Span.Offset), operand);
            return true;
        }
    }
}
