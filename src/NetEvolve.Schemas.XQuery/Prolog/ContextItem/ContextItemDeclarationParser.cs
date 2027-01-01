namespace NetEvolve.Schemas.XQuery.Prolog.ContextItem;

using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare context item</c> and, from XQuery 4.0 on, <c>declare context value</c>:
/// <c>"declare" "context" (("item" ("as" ItemType)?) | ("value" ("as" SequenceType)?)) ((":=" ExprSingle) | ("external" (":=" ExprSingle)?)) Separator</c>. The prolog
/// cursor reads the keywords and the separator; the XPath parser reads the type and the expression.
/// </summary>
internal sealed class ContextItemDeclarationParser : IPrologDeclarationParser
{
    /// <inheritdoc/>
    public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
    {
        declaration = null;
        cursor.SkipBlanks();
        var start = cursor.Position;
        if (!cursor.TryReadWord("declare") || !cursor.TryReadWord("context"))
        {
            return false;
        }

        // XQuery 4.0 adds "value", which takes any sequence type.
        var isValue = cursor.Level >= XQueryVersion.V40 && cursor.TryReadWord("value");
        if (!isValue && !cursor.TryReadWord("item"))
        {
            return false;
        }

        cursor.SkipBlanks();
        var parser = new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level, cursor.SchemaResolver is not null),
            cursor.Position
        );
        SequenceType? type = null;
        if (VariableDeclarationParser.TakeWord(ref parser, "as"))
        {
            type = parser.ParseSequenceTypeHost();

            // The type is an ItemType: no occurrence indicator and no empty-sequence().
            if (!isValue && (type.ItemType is null || type.Occurrence != Occurrence.ExactlyOne))
            {
                throw parser.Failure();
            }
        }

        var isExternal = VariableDeclarationParser.TakeWord(ref parser, "external");
        Expression? initializer = null;
        if (VariableDeclarationParser.TakeAssign(ref parser))
        {
            initializer = parser.ParseNestedExprSingle();
        }
        else if (!isExternal)
        {
            throw parser.Failure();
        }

        cursor.Reset(parser.Current.Span.Offset);
        cursor.ExpectSeparator();
        declaration = new ContextItemDeclaration(
            new SourceSpan(start, cursor.Position - start),
            type,
            initializer,
            isExternal,
            isValue
        );
        return true;
    }
}
