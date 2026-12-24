namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses the setters: <c>declare boundary-space</c>, <c>declare default collation</c>, <c>declare base-uri</c>, <c>declare construction</c>,
/// <c>declare ordering</c>, <c>declare default order</c>, and <c>declare copy-namespaces</c>. It declines every other declaration, in particular
/// the default namespace declarations, which the namespace parser takes.
/// </summary>
internal sealed class SetterDeclarationParser : IPrologDeclarationParser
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

        SetterKind kind;
        string value;
        SourceSpan valueSpan;
        if (cursor.TryReadWord("boundary-space"))
        {
            kind = SetterKind.BoundarySpace;
            value = ReadKeyword(cursor, out valueSpan, "strip", "preserve");
        }
        else if (cursor.TryReadWord("construction"))
        {
            kind = SetterKind.Construction;
            value = ReadKeyword(cursor, out valueSpan, "strip", "preserve");
        }
        else if (cursor.TryReadWord("ordering"))
        {
            kind = SetterKind.OrderingMode;
            value = ReadKeyword(cursor, out valueSpan, "ordered", "unordered");
        }
        else if (cursor.TryReadWord("base-uri"))
        {
            kind = SetterKind.BaseUri;
            value = PrologReader.ReadUriLiteral(cursor, out valueSpan);
        }
        else if (cursor.TryReadWord("copy-namespaces"))
        {
            kind = SetterKind.CopyNamespaces;
            var preserve = ReadKeyword(cursor, out var first, "preserve", "no-preserve");
            PrologReader.Expect(cursor, ',');
            var inherit = ReadKeyword(cursor, out var second, "inherit", "no-inherit");
            value = preserve + "," + inherit;
            valueSpan = new SourceSpan(first.Offset, second.Offset + second.Length - first.Offset);
        }
        else if (cursor.TryReadWord("default"))
        {
            if (cursor.TryReadWord("collation"))
            {
                kind = SetterKind.DefaultCollation;
                value = PrologReader.ReadUriLiteral(cursor, out valueSpan);
            }
            else if (cursor.TryReadWord("order"))
            {
                kind = SetterKind.EmptyOrder;
                PrologReader.ExpectKeyword(cursor, "empty");
                value = ReadKeyword(cursor, out valueSpan, "greatest", "least");
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        cursor.ExpectSeparator();
        declaration = new SetterDeclaration(new SourceSpan(start, cursor.Position - start), kind, value, valueSpan);
        return true;
    }

    private static string ReadKeyword(PrologCursor cursor, out SourceSpan span, params string[] words)
    {
        cursor.SkipBlanks();
        var start = cursor.Position;
        var word = PrologReader.ReadKeyword(cursor, words);
        span = new SourceSpan(start, cursor.Position - start);
        return word;
    }
}
