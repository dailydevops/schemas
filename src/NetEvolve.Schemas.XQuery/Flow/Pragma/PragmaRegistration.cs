namespace NetEvolve.Schemas.XQuery.Flow.Pragma;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the extension expressions (XQuery 1.0, section 3.14): its module initializer stages the primary expression handler for
/// <c>(# name content #) { E }</c> and the lowering.
/// </summary>
/// <remarks>
/// <para>
/// No pragma has a defined meaning here, so every pragma is ignored and the expression evaluates to its operand. An extension expression
/// with empty braces has nothing to evaluate instead and is the error XQST0079, which the specification requires when no pragma is recognized; one
/// without braces is not in the grammar and is the error XPST0003. A pragma is not part of the XPath lexer, whose tokens do not cover <c>(#</c> and the free text of the content, so the handler
/// scans the pragma in the query text itself and restarts the lexer behind it.
/// </para>
/// <para>
/// A name that is not a QName is the error XPST0003, as for any token that the grammar does not allow. The name is resolved when the query is lowered,
/// because the namespaces of the prolog are known only then; it has no default namespace, so a name without a prefix, a prefix that is not declared, and
/// a prefix bound to the empty namespace are the error XPST0081.
/// </para>
/// </remarks>
internal static class PragmaRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new PragmaHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register));
    }
#pragma warning restore CA2255

    private static void Register(LoweringRegistry registry) =>
        registry.Register<PragmaExpression>(static (node, context) => Lower(node, context));

    private static ExecutableNode Lower(PragmaExpression node, LoweringContext context)
    {
        foreach (var pragma in node.Pragmas)
        {
            // The name has no default namespace, and a prefix bound to the empty namespace names nothing. XQuery 3.1 reads a name without a prefix and a
            // Q{} name as a name in no namespace, which is a name that the pragma is ignored for.
            var namespaceUri = pragma.NamespaceUri;
            var inNoNamespace = context.StaticContext.Version >= XPathVersion.V31 && pragma.Prefix is null;
            if (
                namespaceUri is null
                && pragma.Prefix is { } prefix
                && !context.StaticContext.TryResolveNamespace(prefix, out namespaceUri)
            )
            {
                namespaceUri = null;
            }

            if (!inNoNamespace && string.IsNullOrEmpty(namespaceUri))
            {
                throw XQueryErrors.CreateException(
                    "XPST0081",
                    $"The name of the pragma '{pragma.LocalName}' is not in a declared namespace.",
                    pragma.Location.Offset,
                    pragma.Location.Length
                );
            }
        }

        return context.Lower(node.Operand);
    }

    private sealed class PragmaHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var start = parser.Current.Span.Offset;
            if (!StartsPragma(parser.Text, start))
            {
                return false;
            }

            // XQuery 4.0 requires white space after the opening, so "(#" followed by anything else opens a parenthesized QName literal, as in
            // "(#xml:space, #xml:id)"; the parser reads it as an ordinary parenthesized expression.
            if (parser.Version >= XPathVersion.V40 && !IsBlankAt(parser.Text, start + 2))
            {
                return false;
            }

            var text = parser.Text.ToString();
            var cursor = new PrologCursor(text, start);
            var pragmas = new List<PragmaName>();
            var position = start;
            do
            {
                pragmas.Add(ReadPragma(text, ref position, cursor, parser.Version));
                cursor.Reset(position);
                cursor.SkipBlanks();
                position = cursor.Position;
            } while (StartsPragma(text.AsSpan(), position));

            if (position >= text.Length || text[position] != '{')
            {
                throw cursor.Failure("A pragma is followed by the braced expression it encloses.", position);
            }

            parser.ResumeAt(position + 1);
            if (IsBrace(ref parser, '}'))
            {
                throw XQueryErrors.CreateException(
                    "XQST0079",
                    "An extension expression needs an enclosed expression when no pragma is recognized.",
                    position,
                    1
                );
            }

            var operand = parser.ParseNestedExpr();
            if (!IsBrace(ref parser, '}'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1, afterOperand: true);
            expression = new PragmaExpression(parser.SpanFrom(start), pragmas, operand);
            return true;
        }

        private static bool IsBlankAt(ReadOnlySpan<char> text, int offset) =>
            offset < text.Length && IsBlank(text[offset]);

        private static bool StartsPragma(ReadOnlySpan<char> text, int offset) =>
            offset >= 0 && offset + 1 < text.Length && text[offset] == '(' && text[offset + 1] == '#';

        // Pragma ::= "(#" S? QName (S PragmaContents)? "#)"; the contents are free text up to the first "#)".
        private static PragmaName ReadPragma(string text, ref int position, PrologCursor cursor, XPathVersion version)
        {
            var begin = position;
            var index = begin + 2;
            while (index < text.Length && IsBlank(text[index]))
            {
                index++;
            }

            // XQuery 4.0 requires white space after the opening; earlier levels allow the name to follow it directly.
            if (version >= XPathVersion.V40 && index == begin + 2)
            {
                throw cursor.Failure("A pragma opening '(#' is followed by white space.", index);
            }

            var nameStart = index;
            if (version >= XPathVersion.V30 && index + 1 < text.Length && text[index] == 'Q' && text[index + 1] == '{')
            {
                return ReadUriQualifiedPragma(text, ref position, cursor, begin, index);
            }

            while (index < text.Length && IsNameChar(text[index]))
            {
                index++;
            }

            var name = text.Substring(nameStart, index - nameStart);
            if (!TrySplit(name, out var prefix, out var local))
            {
                throw cursor.Failure("A pragma starts with a QName.", nameStart);
            }

            if (index < text.Length && text[index] != '#' && !IsBlank(text[index]))
            {
                throw cursor.Failure("A pragma name is followed by white space or the end of the pragma.", index);
            }

            var end = text.IndexOf("#)", index, StringComparison.Ordinal);
            if (end < 0)
            {
                throw cursor.Failure("A pragma is closed by '#)'.", begin);
            }

            position = end + 2;
            return new PragmaName(new SourceSpan(begin, position - begin), prefix, local);
        }

        // Q{uri}local (XQuery 3.0): the braces hold no braces and the local name follows without blanks.
        private static PragmaName ReadUriQualifiedPragma(
            string text,
            ref int position,
            PrologCursor cursor,
            int begin,
            int nameStart
        )
        {
            var close = text.IndexOfAny(['{', '}'], nameStart + 2);
            if (close < 0 || text[close] == '{')
            {
                throw cursor.Failure("A pragma starts with a QName.", nameStart);
            }

            var index = close + 1;
            while (index < text.Length && IsNameChar(text[index]) && text[index] != ':')
            {
                index++;
            }

            var local = text.Substring(close + 1, index - close - 1);
            if (!IsNCName(local))
            {
                throw cursor.Failure("A pragma starts with a QName.", nameStart);
            }

            if (index < text.Length && text[index] != '#' && !IsBlank(text[index]))
            {
                throw cursor.Failure("A pragma name is followed by white space or the end of the pragma.", index);
            }

            var end = text.IndexOf("#)", index, StringComparison.Ordinal);
            if (end < 0)
            {
                throw cursor.Failure("A pragma is closed by '#)'.", begin);
            }

            position = end + 2;
            var uri = PrologReader.Collapse(text.Substring(nameStart + 2, close - nameStart - 2));
            return new PragmaName(new SourceSpan(begin, position - begin), null, local, uri);
        }

        private static bool TrySplit(string name, out string? prefix, out string local)
        {
            prefix = null;
            local = name;
            var colon = 0;
            while (colon < name.Length && name[colon] != ':')
            {
                colon++;
            }

            if (colon < name.Length)
            {
                prefix = name.Substring(0, colon);
                local = name.Substring(colon + 1);
            }

            return IsNCName(local) && (prefix is null || IsNCName(prefix));
        }

        private static bool IsNCName(string name)
        {
            if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
            {
                return false;
            }

            foreach (var c in name)
            {
                if (c == ':' || !IsNameChar(c))
                {
                    return false;
                }
            }

            return true;
        }

        // A character that can be part of a QName; the colon is checked when the name is split.
        private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ':';

        private static bool IsBlank(char c) => c is ' ' or '\t' or '\r' or '\n';

        private static bool IsBrace(ref ExpressionParser parser, char brace)
        {
            var offset = parser.Current.Span.Offset;
            return parser.Current.Span.Length == 1 && offset < parser.Text.Length && parser.Text[offset] == brace;
        }
    }
}
