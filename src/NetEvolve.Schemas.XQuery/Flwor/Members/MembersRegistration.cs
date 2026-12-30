namespace NetEvolve.Schemas.XQuery.Flwor.Members;

using System.Collections.Generic;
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
/// The feature file of the <c>for member</c>, <c>for key</c>, and <c>for value</c> bindings of XQuery 4.0: its module initializer stages the parser
/// of a <see langword="for"/> clause that takes them, ahead of the parser of the core. Below XQuery 4.0 the parser declines, so the clause is a syntax error there.
/// </summary>
/// <remarks>
/// ForClause ::= "for" ForBinding ("," ForBinding)*; a binding is an item binding, <c>member $m</c>, <c>key $k</c> with an optional <c>value $v</c>, or
/// <c>value $v</c>. The bindings of one clause may be mixed, so this parser reads the whole clause under 4.0 and gives the item bindings to the core clause.
/// </remarks>
internal static class MembersRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.FlworClauseParsers.Stage(static builder =>
            builder.Add(new StructuredForClauseParser(), -1, XQueryVersion.V40)
        );
#pragma warning restore CA2255

    // Whether the current token is the word for of a clause whose first binding is a member, key, or value binding; under 4.0 only.
    internal static bool StartsStructuredFor(ref ExpressionParser parser)
    {
        if (parser.Version < XPathVersion.V40 || !FlworRegistration.IsWord(ref parser, "for"))
        {
            return false;
        }

        var probe = parser;
        _ = probe.Advance();
        return StructuredForClauseParser.KindOf(ref probe) is not null;
    }

    private sealed class StructuredForClauseParser : IFlworClauseParser
    {
        public bool TryParse(ref ExpressionParser parser, out FlworClause? clause)
        {
            clause = null;
            if (parser.Version < XPathVersion.V40 || !FlworRegistration.IsWord(ref parser, "for"))
            {
                return false;
            }

            // A `for` that is followed by neither a variable nor a member, key, or value binding is a window clause, which has a parser of its own.
            var probe = parser;
            _ = probe.Advance();
            if (probe.Current.Kind != XPathTokenKind.Dollar && KindOf(ref probe) is null)
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = FlworRegistration.TakeWord(ref parser, "for");
            var clauses = new List<FlworCoreClause>();
            do
            {
                var bindingStart = parser.Current.Span.Offset;
                var kind = KindOf(ref parser);
                if (kind is not null)
                {
                    _ = FlworRegistration.TakeWord(ref parser, KeywordOf(kind.Value));
                }

                ReadBinding(ref parser, out var name, out var type);

                // AllowingEmpty is part of an item binding only; a member, key, or value binding does not take it.
                var allowingEmpty = kind is null && FlworRegistration.TakeWord(ref parser, "allowing");
                if (allowingEmpty && !FlworRegistration.TakeWord(ref parser, "empty"))
                {
                    throw parser.Failure();
                }

                var position = ReadPosition(ref parser);
                QualifiedName? valueName = null;
                SequenceType? valueType = null;
                QualifiedName? valuePosition = null;
                if (kind == ForBindingKind.Key && FlworRegistration.IsWord(ref parser, "value"))
                {
                    _ = FlworRegistration.TakeWord(ref parser, "value");
                    ReadBinding(ref parser, out var declared, out valueType);
                    valuePosition = ReadPosition(ref parser);
                    valueName = declared;
                    kind = ForBindingKind.KeyValue;
                }

                if (!FlworRegistration.TakeWord(ref parser, "in"))
                {
                    throw parser.Failure();
                }

                var source = parser.ParseNestedExprSingle();
                var location = parser.SpanFrom(bindingStart);
                if (kind is null && Destructuring.DeclaredTypeCoercion.Takes(type))
                {
                    // XQuery 4.0: the declared type of an item coerces each item (see DeclaredTypeCoercion).
                    source = Destructuring.DeclaredTypeCoercion.ForItems(source, type);

                    // The empty sequence that `allowing empty` binds is no item of the source, so the core still checks it against the declaration.
                    type = allowingEmpty ? type : null;
                }

                var binding = new VariableBinding(
                    location,
                    name,
                    source,
                    type,
                    position,
                    kind,
                    valueName,
                    valueType,
                    valuePosition
                );
                clauses.Add(
                    kind is null
                        ? new ForClause(location, [binding], [allowingEmpty])
                        : new StructuredForClause(location, binding)
                );
            } while (FlworRegistration.TakeComma(ref parser));

            clause = new MixedForClause(parser.SpanFrom(start), clauses);
            return true;
        }

        // The keyword member, key, or value of a binding: a word followed by a variable.
        internal static ForBindingKind? KindOf(ref ExpressionParser parser)
        {
            if (!FlworRegistration.FollowedByDollar(ref parser))
            {
                return null;
            }

            return FlworRegistration.IsWord(ref parser, "member") ? ForBindingKind.Member
                : FlworRegistration.IsWord(ref parser, "key") ? ForBindingKind.Key
                : FlworRegistration.IsWord(ref parser, "value") ? ForBindingKind.Value
                : null;
        }

        private static string KeywordOf(ForBindingKind kind) =>
            kind switch
            {
                ForBindingKind.Member => "member",
                ForBindingKind.Value => "value",
                _ => "key",
            };

        // "$" VarName ("as" SequenceType)?
        private static void ReadBinding(ref ExpressionParser parser, out QualifiedName name, out SequenceType? type)
        {
            parser.Expect(XPathTokenKind.Dollar);
            name = parser.ParseVariableNameHost();
            type = null;
            if (FlworRegistration.TakeWord(ref parser, "as"))
            {
                type = parser.ParseSequenceTypeHost();
            }
        }

        // ("at" "$" VarName)?
        private static QualifiedName? ReadPosition(ref ExpressionParser parser)
        {
            if (!FlworRegistration.TakeWord(ref parser, "at"))
            {
                return null;
            }

            parser.Expect(XPathTokenKind.Dollar);
            return parser.ParseVariableNameHost();
        }
    }
}
