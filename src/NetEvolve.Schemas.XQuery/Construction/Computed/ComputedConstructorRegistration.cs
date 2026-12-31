namespace NetEvolve.Schemas.XQuery.Construction.Computed;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the computed constructors (XQuery 1.0, section 3.7.3): its module initializer stages the primary expression handler that
/// reads <c>element</c>, <c>attribute</c>, <c>document</c>, <c>text</c>, <c>comment</c>, and <c>processing-instruction</c> constructors, and the lowering.
/// </summary>
/// <remarks>
/// The XPath 2.0 lexer knows neither braces nor these keywords as constructors: <c>{</c> and <c>}</c> are error tokens that the parser reads only when it
/// consumes them, and the keywords are names. A keyword is a constructor only when a brace, or a name and a brace, follows it, which no XPath expression
/// allows, so <c>element</c>, <c>text</c>, or <c>document</c> alone stays a name test. The handler decides on a copy of the parser and consumes
/// nothing when it declines.
/// </remarks>
internal static class ComputedConstructorRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder =>
            builder.Add(new ComputedConstructorHandler())
        );
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(ComputedConstructorLowering.Register));
    }
#pragma warning restore CA2255

    private sealed class ComputedConstructorHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (!TryReadKeyword(ref parser, out var kind, out var keywordEnd))
            {
                // The namespace constructor is read by the XPath parser; only its reserved names are decided here.
                if (IsReservedNamespaceName(ref parser))
                {
                    expression = ReadAsStep(ref parser, parser.Current.Span.End);
                    return true;
                }

                return false;
            }

            var named =
                kind
                is ComputedConstructorKind.Element
                    or ComputedConstructorKind.Attribute
                    or ComputedConstructorKind.ProcessingInstruction;

            // Decide on a copy: after the keyword comes a brace, or, for a named kind, a name and a brace.
            var probe = parser;
            probe.ResumeAt(keywordEnd);
            if (named && !IsBrace(ref probe, '{') && TryReadName(ref probe, out var probeName))
            {
                // From 4.0 on a bare name that is a reserved word is no constructor name; it is written as a QName literal (`element #div {}`),
                // which the XPath parser reads. The keyword is then the name test of a step and the word reads as the operator or clause word that
                // it is, so `element div {}` divides the step by an empty map. The shared XPath parser would still read the word as a name, so
                // this handler returns the step itself.
                if (parser.Version >= XPathVersion.V40 && ComputedNameKeywords.IsKeyword(parser.TextOf(probeName)))
                {
                    expression = ReadAsStep(ref parser, keywordEnd);
                    return true;
                }

                probe.ResumeAt(probe.Current.Span.End);
            }

            if (!IsBrace(ref probe, '{'))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            parser.ResumeAt(keywordEnd);
            QualifiedName? literal = null;
            Expression? nameExpression = null;
            if (named && !IsBrace(ref parser, '{'))
            {
                _ = TryReadName(ref parser, out var token);
                literal = CreateName(ref parser, token, kind);
                parser.ResumeAt(token.Span.End);
            }

            if (named && literal is null)
            {
                nameExpression = ParseBraced(ref parser, allowEmpty: false)!;
            }

            // The enclosed content expression; empty braces are allowed for element, attribute, and processing instruction, and from 3.1 on for
            // every kind. The name expression stays mandatory.
            var content = ParseBraced(ref parser, allowEmpty: named || parser.Version >= XPathVersion.V31);
            expression = new ComputedConstructorExpression(
                parser.SpanFrom(start),
                kind,
                literal,
                nameExpression,
                content
            );
            return true;
        }

        // `namespace` and a reserved word that a brace follows (XQuery 4.0).
        private static bool IsReservedNamespaceName(ref ExpressionParser parser)
        {
            if (parser.Version < XPathVersion.V40 || !parser.TextOf(parser.Current).SequenceEqual("namespace".AsSpan()))
            {
                return false;
            }

            var probe = parser;
            probe.ResumeAt(parser.Current.Span.End);
            if (!TryReadName(ref probe, out var name) || !ComputedNameKeywords.IsKeyword(probe.TextOf(name)))
            {
                return false;
            }

            probe.ResumeAt(name.Span.End);
            return IsBrace(ref probe, '{');
        }

        // The keyword as the name test of a child step; the lexer goes on behind it as after an operand.
        private static AxisStep ReadAsStep(ref ExpressionParser parser, int keywordEnd)
        {
            var keyword = parser.Current;
            var step = new AxisStep(
                keyword.Span,
                Axis.Child,
                new NameTest(keyword.Span, NameTestKind.QualifiedName, null, parser.TextOf(keyword).ToString()),
                []
            );
            parser.ResumeAt(keywordEnd, afterOperand: true);
            return step;
        }

        // `{` Expr? `}`; leaves the lexer behind the closing brace as after an operand.
        private static Expression? ParseBraced(ref ExpressionParser parser, bool allowEmpty)
        {
            if (!IsBrace(ref parser, '{'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1);
            Expression? inner = null;
            if (!(allowEmpty && IsBrace(ref parser, '}')))
            {
                inner = parser.ParseNestedExpr();
            }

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

        // The current token is a keyword of a constructor when its text is one and no name character follows it.
        private static bool TryReadKeyword(ref ExpressionParser parser, out ComputedConstructorKind kind, out int end)
        {
            kind = default;
            var token = parser.Current;
            end = token.Span.End;
            var text = parser.TextOf(token);
            if (text.Length == 0 || !char.IsLetter(text[0]))
            {
                return false;
            }

            if (text.SequenceEqual("element".AsSpan()))
            {
                kind = ComputedConstructorKind.Element;
            }
            else if (text.SequenceEqual("attribute".AsSpan()))
            {
                kind = ComputedConstructorKind.Attribute;
            }
            else if (text.SequenceEqual("document".AsSpan()))
            {
                kind = ComputedConstructorKind.Document;
            }
            else if (text.SequenceEqual("text".AsSpan()))
            {
                kind = ComputedConstructorKind.Text;
            }
            else if (text.SequenceEqual("comment".AsSpan()))
            {
                kind = ComputedConstructorKind.Comment;
            }
            else if (text.SequenceEqual("processing-instruction".AsSpan()))
            {
                kind = ComputedConstructorKind.ProcessingInstruction;
            }
            else
            {
                return false;
            }

            return true;
        }

        // A QName or NCName token, whatever keyword the lexer reports it as (`return`, `div`, and `for` are valid names).
        private static bool TryReadName(ref ExpressionParser parser, out XPathToken token)
        {
            token = parser.Current;
            var text = parser.TextOf(token);
            if (text.Length == 0)
            {
                return false;
            }

            // Q{uri}local: the lexer reads it as one token only from XQuery 3.0 on, and guarantees both braces and the local name.
            if (token.Kind == XPathTokenKind.BracedName)
            {
                return true;
            }

            var colon = text.IndexOf(':');
            return colon < 0
                ? IsNcName(text)
                : colon > 0 && IsNcName(text.Slice(0, colon)) && IsNcName(text.Slice(colon + 1));
        }

        private static bool IsNcName(ReadOnlySpan<char> text)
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

        private static QualifiedName CreateName(
            ref ExpressionParser parser,
            XPathToken token,
            ComputedConstructorKind kind
        )
        {
            var text = parser.TextOf(token).ToString();
            if (token.Kind == XPathTokenKind.BracedName)
            {
                // The target of a processing instruction is an NCName.
                if (kind == ComputedConstructorKind.ProcessingInstruction)
                {
                    throw parser.Failure();
                }

                var close = text.AsSpan().IndexOf('}');
                return new QualifiedName(
                    token.Span,
                    null,
                    text.Substring(close + 1),
                    PrologReader.Collapse(
                        XQueryStringLiterals.DecodeReferences(text.AsSpan(2, close - 2), token.Span.Offset + 2)
                    )
                );
            }

            var colon = text.AsSpan().IndexOf(':');

            // The target of a processing instruction is an NCName.
            if (kind == ComputedConstructorKind.ProcessingInstruction && colon >= 0)
            {
                throw parser.Failure();
            }

            return colon < 0
                ? new QualifiedName(token.Span, null, text)
                : new QualifiedName(token.Span, text.Substring(0, colon), text.Substring(colon + 1));
        }
    }
}
