namespace NetEvolve.Schemas.XQuery.Flow.Unordered;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the ordered and unordered expressions (XQuery 1.0, section 3.13): its module initializer stages the primary expression
/// handler for <c>ordered { E }</c> and <c>unordered { E }</c> and the lowering.
/// </summary>
/// <remarks>
/// The ordering mode only allows an implementation to return the result of a path or FLWOR expression in an implementation-dependent order; this
/// engine never exploits it, so both expressions evaluate to the sequence of their operand. <c>ordered</c> and <c>unordered</c> are keywords only
/// when a brace follows, so a name test and the call of <c>fn:unordered</c> keep their meaning.
/// </remarks>
internal static class OrderingRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new OrderingHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register));
    }
#pragma warning restore CA2255

    // The mode changes nothing that an evaluation can observe, so the expression is its operand.
    private static void Register(LoweringRegistry registry) =>
        registry.Register<OrderingExpression>(static (node, context) => context.Lower(node.Operand));

    private sealed class OrderingHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var token = parser.Current;
            var text = parser.TextOf(token);
            var ordered = text.SequenceEqual("ordered".AsSpan());
            if (!ordered && !text.SequenceEqual("unordered".AsSpan()))
            {
                return false;
            }

            // Decide on a copy: only a brace after the keyword makes it an expression.
            var probe = parser;
            probe.ResumeAt(token.Span.End);
            if (!IsBrace(ref probe, '{'))
            {
                return false;
            }

            parser.ResumeAt(token.Span.End);
            var open = parser.Current.Span.Offset;
            parser.ResumeAt(open + 1);
            var operand = EnclosedExpressions.Parse(ref parser, open);
            if (!IsBrace(ref parser, '}'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1, afterOperand: true);
            expression = new OrderingExpression(parser.SpanFrom(token.Span.Offset), ordered, operand);
            return true;
        }
    }

    private static bool IsBrace(ref ExpressionParser parser, char brace)
    {
        var offset = parser.Current.Span.Offset;
        return parser.Current.Span.Length == 1 && offset < parser.Text.Length && parser.Text[offset] == brace;
    }
}
