namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare function</c>: <c>QName "(" ParamListWithDefaults? ")" ("as" SequenceType)? (EnclosedExpr | "external") Separator</c>. The prolog cursor reads
/// the keywords, the name, and the separator, so that a reserved word is a valid function name; the XPath parser reads the parameters, the types, and the
/// body, which holds the nodes of the registered features.
/// </summary>
/// <remarks>
/// The XPath lexer of level 1.0 does not know the braces or <c>external</c>: a brace arrives as an error token and <c>external</c> as a name, so the parser matches
/// them by their text and restarts the lexer behind them, as the computed constructors and <c>declare variable</c> do.
/// </remarks>
internal sealed class FunctionDeclarationParser : IPrologDeclarationParser
{
    /// <inheritdoc/>
    public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
    {
        declaration = null;
        cursor.SkipBlanks();
        var start = cursor.Position;
        if (!cursor.TryReadWord("declare"))
        {
            return false;
        }

        var annotations = AnnotationReader.Read(cursor);
        if (!cursor.TryReadWord("function"))
        {
            return false;
        }

        var localName = PrologReader.ReadEQName(cursor, out var nameSpan, out var prefix, out var namespaceUri);

        // An unprefixed name that the grammar reserves for a node test, a type test, or a keyword expression cannot name a function (XQuery 3.0, section 4.18).
        if (
            prefix.Length == 0
            && namespaceUri is null
            && cursor.Level >= XQueryVersion.V30
            && IsReserved(localName, cursor.Level)
        )
        {
            throw cursor.Failure($"'{localName}' is a reserved function name.", nameSpan.Offset);
        }

        cursor.SkipBlanks();
        var parser = new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level, cursor.SchemaResolver is not null),
            cursor.Position
        );
        parser.Expect(XPathTokenKind.LeftParen);
        var parameters = new List<FunctionParameter>();
        if (parser.Current.Kind != XPathTokenKind.RightParen)
        {
            while (true)
            {
                parser.Expect(XPathTokenKind.Dollar);
                var name = parser.ParseVariableNameHost();
                SequenceType? type = null;
                if (TakeWord(ref parser, "as"))
                {
                    type = parser.ParseSequenceTypeHost();
                }

                // A default value belongs to the XQuery 4.0 draft; the lower levels keep their syntax error at the colon.
                Expression? defaultValue = null;
                if (cursor.Level >= XQueryVersion.V40 && TakeAssign(ref parser))
                {
                    defaultValue = parser.ParseNestedExprSingle();
                }

                parameters.Add(new FunctionParameter(name, type, defaultValue));
                if (parser.Current.Kind != XPathTokenKind.Comma)
                {
                    break;
                }

                parser.Expect(XPathTokenKind.Comma);
            }
        }

        parser.Expect(XPathTokenKind.RightParen);
        SequenceType? returnType = null;
        if (TakeWord(ref parser, "as"))
        {
            returnType = parser.ParseSequenceTypeHost();
        }

        Expression? body = null;
        int end;
        if (TakeWord(ref parser, "external"))
        {
            end = parser.Current.Span.Offset;
        }
        else
        {
            if (!IsBrace(ref parser, '{'))
            {
                throw parser.Failure();
            }

            var open = parser.Current.Span.Offset;
            parser.ResumeAt(open + 1);
            body = EnclosedExpressions.Parse(ref parser, open);
            if (!IsBrace(ref parser, '}'))
            {
                throw parser.Failure();
            }

            end = parser.Current.Span.Offset + 1;
        }

        // The parser stops at the first token that cannot continue the expression; the separator is the prolog's to read.
        cursor.Reset(end);
        cursor.ExpectSeparator();
        declaration = new FunctionDeclaration(
            new SourceSpan(start, cursor.Position - start),
            prefix.Length == 0 ? null : prefix,
            localName,
            nameSpan,
            parameters,
            returnType,
            body,
            namespaceUri,
            annotations
        );
        return true;
    }

    private static bool IsBrace(ref ExpressionParser parser, char brace)
    {
        var offset = parser.Current.Span.Offset;
        return parser.Current.Span.Length == 1 && offset < parser.Text.Length && parser.Text[offset] == brace;
    }

    // The XPath lexer reads ":=" as an error token at the colon or as a token of its own, so the text decides, as in declare variable.
    private static bool TakeAssign(ref ExpressionParser parser)
    {
        var token = parser.Current;
        var offset = token.Span.Offset;
        if (
            token.Kind is not (XPathTokenKind.Error or XPathTokenKind.ColonEqual)
            || offset + 1 >= parser.Text.Length
            || parser.Text[offset] != ':'
            || parser.Text[offset + 1] != '='
        )
        {
            return false;
        }

        parser.ResumeAt(offset + 2);
        return true;
    }

    private static bool TakeWord(ref ExpressionParser parser, string word)
    {
        if (!parser.TextOf(parser.Current).SequenceEqual(word.AsSpan()))
        {
            return false;
        }

        parser.ResumeAt(parser.Current.Span.End);
        return true;
    }

    private static bool IsReserved(string name, XQueryVersion level) =>
        name
            is "attribute"
                or "comment"
                or "document-node"
                or "element"
                or "function"
                or "if"
                or "item"
                or "namespace-node"
                or "node"
                or "processing-instruction"
                or "schema-attribute"
                or "schema-element"
                or "switch"
                or "text"
                or "typeswitch"
        || (level < XQueryVersion.V40 && name is "empty-sequence")
        || (level >= XQueryVersion.V31 && name is "array" or "map");
}
