namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the try/catch expression (XQuery 3.0, section 3.15): its module initializer stages the handler that reads
/// <c>try { E } catch N | N ... { R } ...</c> and the lowering. The expression is not part of XQuery 1.0, where <see langword="try"/> stays a name.
/// XQuery 3.1 allows empty braces in the try and catch clauses. XQuery 4.0 adds <c>finally { F }</c> and the variables <c>err:stack-trace</c> and <c>err:map</c>.
/// </summary>
/// <remarks>
/// The XPath lexer does not know the keywords, so the parser matches them by their text and restarts the lexer behind each one. The name tests of
/// a catch clause are read from the text, because the lexer reads <c>*</c> and <c>*:n</c> as operators and the host has no member for a name test.
/// </remarks>
internal static class TryCatchRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.ExprSingleHandlers.Stage(static builder =>
            builder.Add(new TryCatchHandler(), since: XQueryVersion.V30)
        );
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register, since: XQueryVersion.V30));
    }
#pragma warning restore CA2255

    private static void Register(LoweringRegistry registry) =>
        registry.Register<TryCatchExpression>(static (node, context) => Lower(node, context));

    // Each catch expression is lowered with the err: variables in scope and no other clause sees them.
    private static TryCatchNode Lower(TryCatchExpression node, LoweringContext context)
    {
        var variableCount =
            LanguageLevel.Of(context.StaticContext.Version) >= XQueryVersion.V40
                ? TryCatchNode.ErrorVariableNames.Count
                : TryCatchNode.VariableCount30;
        var target = context.Lower(node.Target);
        var catches = new TryCatchNode.Clause[node.Catches.Count];
        for (var i = 0; i < catches.Length; i++)
        {
            var clause = node.Catches[i];
            var tests = new CatchNameTest.ResolvedCatchTest[clause.Tests.Count];
            for (var t = 0; t < tests.Length; t++)
            {
                tests[t] = clause.Tests[t].Resolve(context.StaticContext);
            }

            catches[i] = new TryCatchNode.Clause(tests, LowerResult(context, clause, variableCount));
        }

        // The finally clause is lowered outside every catch scope, so it sees no err: variable.
        var @finally = node.Finally is null ? null : context.Lower(node.Finally);
        // An error that no inner expression located is reported at the start of the target, in the module of the try expression.
        var fallback = context.StaticContext.ErrorPositions?.Locate(node.Target.Location.Offset);
        return new TryCatchNode(target, catches, @finally, variableCount, fallback);
    }

    private static ExecutableNode LowerResult(LoweringContext context, CatchClause clause, int variableCount)
    {
        var names = TryCatchNode.ErrorVariableNames;
        var scopes = new LoweringContext.VariableScope[variableCount];
        var declared = 0;
        try
        {
            for (; declared < scopes.Length; declared++)
            {
                scopes[declared] = context.DeclareVariable(
                    new QualifiedName(clause.Location, null, names[declared], XPathErrorCode.StandardNamespace)
                );
            }

            return context.Lower(clause.Result);
        }
        finally
        {
            // The scopes end in the opposite order of their declaration.
            while (declared > 0)
            {
                scopes[--declared].Dispose();
            }
        }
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

    // `try` is a keyword only when a brace follows; the lookahead runs on a copy.
    private static bool StartsTryCatch(ref ExpressionParser parser)
    {
        if (!IsWord(ref parser, "try"))
        {
            return false;
        }

        var probe = parser;
        _ = probe.Advance();
        return probe.Current.Kind == XPathTokenKind.LeftBrace;
    }

    private static int SkipSpace(ReadOnlySpan<char> text, int position)
    {
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position]))
            {
                position++;
            }
            else if (text[position] == '(' && position + 1 < text.Length && text[position + 1] == ':')
            {
                position = SkipComment(text, position);
            }
            else
            {
                break;
            }
        }

        return position;
    }

    // XQuery comments nest; an unterminated one ends at the end of the text, where the parser then fails.
    private static int SkipComment(ReadOnlySpan<char> text, int position)
    {
        var depth = 0;
        while (position < text.Length)
        {
            if (text[position] == '(' && position + 1 < text.Length && text[position + 1] == ':')
            {
                depth++;
                position += 2;
            }
            else if (text[position] == ':' && position + 1 < text.Length && text[position + 1] == ')')
            {
                depth--;
                position += 2;
                if (depth == 0)
                {
                    return position;
                }
            }
            else
            {
                position++;
            }
        }

        return position;
    }

    private static int SkipNCName(ReadOnlySpan<char> text, int position)
    {
        if (position >= text.Length || !XmlNames.IsNCNameStart(text[position]))
        {
            return position;
        }

        position++;
        while (position < text.Length && XmlNames.IsNCNameChar(text[position]))
        {
            position++;
        }

        return position;
    }

    // NameTest ::= QName | Wildcard, read at an offset; the name test ends at the returned offset.
    private static CatchNameTest ReadNameTest(ref ExpressionParser parser, int start, out int end)
    {
        var text = parser.Text;
        var position = start;
        string? prefix = null;
        string? namespaceUri = null;
        var anyNamespace = false;
        string? localName;
        if (position < text.Length && text[position] == '*')
        {
            position++;
            anyNamespace = true;
            if (position < text.Length && text[position] == ':')
            {
                var local = SkipNCName(text, position + 1);
                if (local == position + 1)
                {
                    throw parser.Failure();
                }

                localName = text.Slice(position + 1, local - position - 1).ToString();
                position = local;
            }
            else
            {
                localName = null;
            }
        }
        else if (position + 1 < text.Length && text[position] == 'Q' && text[position + 1] == '{')
        {
            var close = text.Slice(position + 2).IndexOf('}');
            if (close < 0)
            {
                throw parser.Failure();
            }

            namespaceUri = PrologReader.Collapse(
                XQueryStringLiterals.DecodeReferences(text.Slice(position + 2, close), position + 2)
            );
            position += close + 3;
            (localName, position) = ReadLocalPart(ref parser, text, position);
        }
        else
        {
            var name = SkipNCName(text, position);
            if (name == position)
            {
                throw parser.Failure();
            }

            var first = text.Slice(position, name - position).ToString();
            position = name;
            if (
                position < text.Length
                && text[position] == ':'
                && !(position + 1 < text.Length && text[position + 1] == ':')
            )
            {
                prefix = first;
                position++;
                (localName, position) = ReadLocalPart(ref parser, text, position);
            }
            else
            {
                localName = first;
            }
        }

        end = position;
        return new CatchNameTest(new SourceSpan(start, end - start), prefix, namespaceUri, localName, anyNamespace);
    }

    // The local part after a prefix or a braced namespace: an NCName or `*`.
    private static (string? LocalName, int End) ReadLocalPart(
        ref ExpressionParser parser,
        ReadOnlySpan<char> text,
        int position
    )
    {
        if (position < text.Length && text[position] == '*')
        {
            return (null, position + 1);
        }

        var end = SkipNCName(text, position);
        if (end == position)
        {
            throw parser.Failure();
        }

        return (text.Slice(position, end - position).ToString(), end);
    }

    // XQuery 3.1 allows empty braces.
    private static Expression ReadEnclosed(ref ExpressionParser parser)
    {
        var start = parser.Current.Span.Offset;
        parser.Expect(XPathTokenKind.LeftBrace);
        if (parser.Current.Kind == XPathTokenKind.RightBrace && LanguageLevel.Of(parser.Version) >= XQueryVersion.V31)
        {
            parser.Expect(XPathTokenKind.RightBrace);
            return new ParenthesizedExpression(parser.SpanFrom(start), null);
        }

        var expression = parser.ParseNestedExpr();
        parser.Expect(XPathTokenKind.RightBrace);
        return expression;
    }

    private sealed class TryCatchHandler : IExprSingleHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (!StartsTryCatch(ref parser))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = TakeWord(ref parser, "try");
            var target = ReadEnclosed(ref parser);

            var catches = new List<CatchClause>();
            while (IsWord(ref parser, "catch"))
            {
                var clauseStart = parser.Current.Span.Offset;
                var tests = new List<CatchNameTest>();
                var position = parser.Current.Span.End;
                while (true)
                {
                    position = SkipSpace(parser.Text, position);
                    tests.Add(ReadNameTest(ref parser, position, out position));
                    position = SkipSpace(parser.Text, position);
                    if (position < parser.Text.Length && parser.Text[position] == '|')
                    {
                        position++;
                        continue;
                    }

                    break;
                }

                parser.ResumeAt(position);
                var result = ReadEnclosed(ref parser);
                catches.Add(new CatchClause(parser.SpanFrom(clauseStart), tests, result));
            }

            Expression? @finally = null;
            if (LanguageLevel.Of(parser.Version) >= XQueryVersion.V40 && TakeWord(ref parser, "finally"))
            {
                @finally = ReadEnclosed(ref parser);
            }

            if (catches.Count == 0 && @finally is null)
            {
                throw parser.Failure();
            }

            expression = new TryCatchExpression(parser.SpanFrom(start), target, catches, @finally);
            return true;
        }
    }
}
