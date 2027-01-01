namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare type</c>: <c>"declare" Annotation* "type" EQName "as" ItemType Separator</c>. The prolog cursor reads the keywords, the name, and the
/// separator; the XPath parser reads the item type.
/// </summary>
internal sealed class TypeDeclarationParser : IPrologDeclarationParser
{
    /// <inheritdoc/>
    public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
    {
        declaration = null;

        // The registry hands every level above 1.0 all parsers, so the level is checked here: the declaration belongs to the 4.0 draft.
        if (cursor.Level < XQueryVersion.V40)
        {
            return false;
        }

        cursor.SkipBlanks();
        var start = cursor.Position;
        if (!cursor.TryReadWord("declare"))
        {
            return false;
        }

        var annotations = AnnotationReader.Read(cursor);
        if (!cursor.TryReadWord("type"))
        {
            return false;
        }

        var local = PrologReader.ReadEQName(cursor, out var nameSpan, out var prefix, out var namespaceUri);
        cursor.SkipBlanks();
        var parser = new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level, cursor.SchemaResolver is not null),
            cursor.Position
        );
        if (!VariableDeclarationParser.TakeWord(ref parser, "as"))
        {
            throw parser.Failure();
        }

        var definition = parser.ParseSequenceTypeHost();

        // The definition is an ItemType: no occurrence indicator and no empty-sequence().
        if (definition.ItemType is null || definition.Occurrence != Occurrence.ExactlyOne)
        {
            throw parser.Failure();
        }

        cursor.Reset(parser.Current.Span.Offset);
        cursor.ExpectSeparator();
        declaration = new TypeDeclaration(
            new SourceSpan(start, cursor.Position - start),
            new QualifiedName(nameSpan, prefix.Length == 0 ? null : prefix, local, namespaceUri),
            definition,
            annotations
        );
        return true;
    }
}
