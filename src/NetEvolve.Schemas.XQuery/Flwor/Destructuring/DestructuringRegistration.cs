namespace NetEvolve.Schemas.XQuery.Flwor.Destructuring;

using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Flwor.Core;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the XQuery 4.0 <see langword="let"/> clause: its module initializer stages the parser of a <see langword="let"/> clause ahead of the
/// parser of the core. Below XQuery 4.0 the parser declines, so the core clause reads the query as before.
/// </summary>
/// <remarks>
/// <para>
/// LetBinding ::= <c>$ VarName (as T)? := E</c> | <c>$( $a, $b ) (as T)? := E</c> | <c>$[ $a, $b ] (as T)? := E</c> | <c>${ $a, $b } (as T)? := E</c>.
/// A destructuring binding is expanded as the XPath package expands it: the value is bound to a variable that no query can name, then each
/// variable is bound from it in order, by <c>fn:items-at</c> and <c>fn:subsequence</c>, by the lookup operator with the position, or by the
/// lookup operator with the local name. A later variable of the same name hides an earlier one.
/// </para>
/// <para>The declared types coerce the value, see <see cref="DeclaredTypeCoercion"/>.</para>
/// </remarks>
internal static class DestructuringRegistration
{
    private const string TemporaryNamespace = "urn:netevolve:schemas:xquery:destructuring";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new LetClauseParser(), -1, XQueryVersion.V40)
        );
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(BoundedCoercionExpression.Register));
    }
#pragma warning restore CA2255

    private sealed class LetClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (
                parser.Version < XPathVersion.V40
                || !FlworRegistration.IsWord(ref parser, "let")
                || !FlworRegistration.FollowedByDollar(ref parser)
            )
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "let");
            var bindings = new List<VariableBinding>();
            do
            {
                ReadBinding(ref parser, bindings);
            } while (FlworRegistration.TakeComma(ref parser));

            clause = new LetClause(parser.SpanFrom(start), bindings);
            return true;
        }

        private static void ReadBinding(ref ExpressionParser parser, List<VariableBinding> bindings)
        {
            var start = parser.Current.Span.Offset;
            parser.Expect(XPathTokenKind.Dollar);
            if (
                parser.Current.Kind
                is XPathTokenKind.LeftParen
                    or XPathTokenKind.LeftBracket
                    or XPathTokenKind.LeftBrace
            )
            {
                ReadDestructuring(ref parser, start, bindings);
                return;
            }

            var name = parser.ParseVariableNameHost();
            SequenceType? type = null;
            if (FlworRegistration.TakeWord(ref parser, "as"))
            {
                type = parser.ParseSequenceTypeHost();
            }

            if (!FlworRegistration.TakeAssign(ref parser))
            {
                throw parser.Failure();
            }

            var source = parser.ParseNestedExprSingle();
            bindings.Add(
                new VariableBinding(parser.SpanFrom(start), name, DeclaredTypeCoercion.ForValue(source, type))
            );
        }

        private static void ReadDestructuring(ref ExpressionParser parser, int start, List<VariableBinding> bindings)
        {
            var opener = parser.Current.Kind;
            _ = parser.Advance();
            var closer = opener switch
            {
                XPathTokenKind.LeftParen => XPathTokenKind.RightParen,
                XPathTokenKind.LeftBracket => XPathTokenKind.RightBracket,
                _ => XPathTokenKind.RightBrace,
            };
            var targets = new List<(QualifiedName Name, SequenceType? Type, int Offset)>();
            do
            {
                var targetStart = parser.Current.Span.Offset;
                parser.Expect(XPathTokenKind.Dollar);
                var name = parser.ParseVariableNameHost();
                SequenceType? targetType = null;
                if (FlworRegistration.TakeWord(ref parser, "as"))
                {
                    targetType = parser.ParseSequenceTypeHost();
                }

                targets.Add((name, targetType, targetStart));
            } while (FlworRegistration.TakeComma(ref parser));

            parser.Expect(closer);
            SequenceType? declared = null;
            if (FlworRegistration.TakeWord(ref parser, "as"))
            {
                declared = parser.ParseSequenceTypeHost();
            }

            if (!FlworRegistration.TakeAssign(ref parser))
            {
                throw parser.Failure();
            }

            var source = parser.ParseNestedExprSingle();
            var span = parser.SpanFrom(start);
            var temporary = new QualifiedName(
                span,
                null,
                "destructuring-" + start.ToString(CultureInfo.InvariantCulture),
                TemporaryNamespace
            );
            var container = opener switch
            {
                XPathTokenKind.LeftBracket => new SequenceType(span, new AnyArrayTest(span), Occurrence.ExactlyOne),
                XPathTokenKind.LeftBrace => new SequenceType(span, new AnyMapTest(span), Occurrence.ExactlyOne),
                _ => null,
            };
            bindings.Add(
                new VariableBinding(span, temporary, DeclaredTypeCoercion.ForValue(source, declared ?? container))
            );
            if (declared is not null && container is not null)
            {
                // The value coerced to the declared type has to be a single array or map, whatever that type allows.
                var coerced = new VariableReference(span, temporary);
                temporary = new QualifiedName(span, null, temporary.LocalName + "-container", TemporaryNamespace);
                bindings.Add(new VariableBinding(span, temporary, DeclaredTypeCoercion.ForValue(coerced, container)));
            }

            for (var i = 0; i < targets.Count; i++)
            {
                var (name, type, offset) = targets[i];
                var targetSpan = parser.SpanFrom(offset);
                var ordinal = (i + 1).ToString(CultureInfo.InvariantCulture);
                var holder = new VariableReference(targetSpan, temporary);
                Expression value;
                if (opener == XPathTokenKind.LeftParen)
                {
                    // The last variable takes the rest of the sequence, every other one the single item at its position.
                    var function = i == targets.Count - 1 ? "subsequence" : "items-at";
                    value = new FunctionCall(
                        targetSpan,
                        new QualifiedName(targetSpan, null, function, FunctionNamespace),
                        [holder, new IntegerLiteral(targetSpan, ordinal)]
                    );
                }
                else if (opener == XPathTokenKind.LeftBracket)
                {
                    value = new LookupExpression(
                        targetSpan,
                        holder,
                        LookupKeyKind.Integer,
                        null,
                        new IntegerLiteral(targetSpan, ordinal)
                    );
                }
                else
                {
                    value = new LookupExpression(targetSpan, holder, LookupKeyKind.Name, name.LocalName, null);
                }

                bindings.Add(new VariableBinding(targetSpan, name, DeclaredTypeCoercion.ForValue(value, type)));
            }
        }
    }
}
