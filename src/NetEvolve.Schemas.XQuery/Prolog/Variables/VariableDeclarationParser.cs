namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare variable</c>: <c>"$" VarName TypeDeclaration? (":=" ExprSingle | "external") Separator</c>. The prolog cursor reads the
/// keywords and the separator; the XPath parser reads the name, the type, and the initializing expression, which holds the nodes of the registered features.
/// </summary>
/// <remarks>
/// The XPath lexer of level 1.0 does not know <c>:=</c> or <c>external</c>: <c>:=</c> arrives as an error token at the colon and <c>external</c> as a name, so the
/// parser matches them by their text and restarts the lexer behind them, as the FLWOR <see langword="let"/> clause does.
/// </remarks>
internal sealed class VariableDeclarationParser : IPrologDeclarationParser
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
        if (!cursor.TryReadWord("variable"))
        {
            return false;
        }

        cursor.SkipBlanks();
        var parser = new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level),
            cursor.Position
        );
        parser.Expect(XPathTokenKind.Dollar);
        var name = parser.ParseVariableNameHost();
        SequenceType? type = null;
        if (TakeWord(ref parser, "as"))
        {
            type = parser.ParseSequenceTypeHost();
        }

        Expression? initializer = null;
        if (!TakeWord(ref parser, "external"))
        {
            if (!TakeAssign(ref parser))
            {
                throw parser.Failure();
            }

            initializer = parser.ParseNestedExprSingle();
        }

        // The parser stops at the first token that cannot continue the expression; the separator is the prolog's to read.
        cursor.Reset(parser.Current.Span.Offset);
        cursor.ExpectSeparator();
        declaration = new VariableDeclaration(
            new SourceSpan(start, cursor.Position - start),
            name,
            type,
            initializer,
            annotations
        );
        return true;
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
}
