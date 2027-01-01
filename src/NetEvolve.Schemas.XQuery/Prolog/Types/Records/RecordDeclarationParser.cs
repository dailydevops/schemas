namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare record</c>: <c>"declare" Annotation* "record" EQName ("extends" EQName)? "(" (LabeledFieldDecl ("," LabeledFieldDecl)*)? ")" ("where" ExprSingle)?
/// Separator</c>, where a field is <c>NCName ("as" SequenceType)? (":=" ExprSingle)?</c> or <c>"%fixed" NCName ("as" SequenceType)? ":=" ExprSingle</c>. The prolog cursor
/// reads the keywords, the names, and the punctuation; the XPath parser reads the types and the expressions.
/// </summary>
internal sealed class RecordDeclarationParser : IPrologDeclarationParser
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
        if (!cursor.TryReadWord("record"))
        {
            return false;
        }

        var name = ReadName(cursor);
        QualifiedName? baseName = null;
        if (cursor.TryReadWord("extends"))
        {
            baseName = ReadName(cursor);
        }

        Expect(cursor, '(');
        var fields = new List<RecordFieldDeclaration>();
        if (!TryTake(cursor, ')'))
        {
            do
            {
                fields.Add(ReadField(cursor));
            } while (TryTake(cursor, ','));

            Expect(cursor, ')');
        }

        Expression? constraint = null;
        if (cursor.TryReadWord("where"))
        {
            var parser = NewParser(cursor);
            constraint = parser.ParseNestedExprSingle();
            cursor.Reset(parser.Current.Span.Offset);
        }

        cursor.ExpectSeparator();
        declaration = new RecordDeclaration(
            new SourceSpan(start, cursor.Position - start),
            name,
            baseName,
            fields,
            constraint,
            annotations
        );
        return true;
    }

    private static RecordFieldDeclaration ReadField(PrologCursor cursor)
    {
        var annotations = AnnotationReader.Read(cursor);
        var isFixed = false;
        foreach (var annotation in annotations)
        {
            // The only annotation of a field is %fixed, in no namespace.
            if (
                annotation.Name.Prefix is not null
                || annotation.Name.NamespaceUri is not null
                || annotation.Name.LocalName != "fixed"
                || isFixed
            )
            {
                throw cursor.Failure(
                    "A field of a record declaration can only be annotated with %fixed.",
                    annotation.Location.Offset
                );
            }

            isFixed = true;
        }

        var name = PrologReader.ReadNcName(cursor, out var span);
        SequenceType? type = null;
        if (cursor.TryReadWord("as"))
        {
            var parser = NewParser(cursor);
            type = parser.ParseSequenceTypeHost();
            cursor.Reset(parser.Current.Span.Offset);
        }

        Expression? initializer = null;
        cursor.SkipBlanks();
        var at = cursor.Position;
        if (at + 1 < cursor.Text.Length && cursor.Text[at] == ':' && cursor.Text[at + 1] == '=')
        {
            cursor.Reset(at + 2);
            var parser = NewParser(cursor);
            initializer = parser.ParseNestedExprSingle();
            cursor.Reset(parser.Current.Span.Offset);
        }
        else if (isFixed)
        {
            throw cursor.Failure("A fixed field needs an initializing expression.", at);
        }

        return new RecordFieldDeclaration(name, span, type, initializer, isFixed);
    }

    private static QualifiedName ReadName(PrologCursor cursor)
    {
        var local = PrologReader.ReadEQName(cursor, out var span, out var prefix, out var namespaceUri);
        return new QualifiedName(span, prefix.Length == 0 ? null : prefix, local, namespaceUri);
    }

    private static ExpressionParser NewParser(PrologCursor cursor)
    {
        cursor.SkipBlanks();
        return new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level, cursor.SchemaResolver is not null),
            cursor.Position
        );
    }

    private static bool TryTake(PrologCursor cursor, char c)
    {
        cursor.SkipBlanks();
        if (cursor.Position < cursor.Text.Length && cursor.Text[cursor.Position] == c)
        {
            cursor.Reset(cursor.Position + 1);
            return true;
        }

        return false;
    }

    private static void Expect(PrologCursor cursor, char c)
    {
        if (!TryTake(cursor, c))
        {
            throw cursor.Failure($"'{c}' is expected in a record declaration.", cursor.Position);
        }
    }
}
