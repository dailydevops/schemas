#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Construction.Namespace;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the computed namespace constructor (XQuery 3.0, section 3.9.3.7): its module initializer stages the primary expression handler
/// that reads <c>namespace prefix { uri }</c> and <c>namespace { prefix } { uri }</c>, and the lowering. Both apply from XQuery 3.0 on.
/// </summary>
/// <remarks>
/// <see langword="namespace"/> is a constructor only when a brace, or an NCName and a brace, follows it, which no XPath expression allows, so the axis
/// <c>namespace::</c> and a name test <see langword="namespace"/> stay as they are. The handler decides on a copy of the parser and consumes nothing when it declines.
/// </remarks>
internal static class ComputedNamespaceRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder =>
            builder.Add(new ComputedNamespaceHandler(), since: XQueryVersion.V30)
        );
        XQueryExtensions.Lowerings.Stage(static builder =>
            builder.Add(ComputedNamespaceLowering.Register, since: XQueryVersion.V30)
        );
    }
#pragma warning restore CA2255

    private sealed class ComputedNamespaceHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var keyword = parser.Current;
            if (!parser.TextOf(keyword).SequenceEqual("namespace".AsSpan()))
            {
                return false;
            }

            // Decide on a copy: after the keyword comes a brace, or an NCName and a brace.
            var probe = parser;
            probe.ResumeAt(keyword.Span.End);
            if (!IsBrace(ref probe, '{') && IsName(parser.TextOf(probe.Current)))
            {
                probe.ResumeAt(probe.Current.Span.End);
            }

            if (!IsBrace(ref probe, '{'))
            {
                return false;
            }

            var start = keyword.Span.Offset;
            parser.ResumeAt(keyword.Span.End);
            string? literal = null;
            Expression? prefixExpression = null;
            if (!IsBrace(ref parser, '{'))
            {
                var token = parser.Current;
                literal = parser.TextOf(token).ToString();
                parser.ResumeAt(token.Span.End);
            }
            else
            {
                prefixExpression = ParseBraced(ref parser);
            }

            var uri = ParseBraced(ref parser);
            expression = new ComputedNamespaceExpression(parser.SpanFrom(start), literal, prefixExpression, uri);
            return true;
        }

        // `{` Expr `}`; leaves the lexer behind the closing brace as after an operand.
        private static Expression ParseBraced(ref ExpressionParser parser)
        {
            if (!IsBrace(ref parser, '{'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1);
            var inner = parser.ParseNestedExpr();
            if (!IsBrace(ref parser, '}'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1, afterOperand: true);
            return inner;
        }

        private static bool IsBrace(ref ExpressionParser parser, char brace)
        {
            var offset = parser.Current.Span.Offset;
            return parser.Current.Span.Length == 1 && offset < parser.Text.Length && parser.Text[offset] == brace;
        }

        // The prefix is an NCName, whatever keyword the lexer reports it as (`return`, `div`, and `namespace` are valid names).
        private static bool IsName(ReadOnlySpan<char> text)
        {
            if (text.Length == 0 || !(char.IsLetter(text[0]) || text[0] == '_'))
            {
                return false;
            }

            foreach (var c in text)
            {
                if (!(char.IsLetterOrDigit(c) || c is '_' or '-' or '.'))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
