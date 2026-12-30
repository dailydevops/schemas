namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>declare namespace</c> and the two default namespace declarations. It declines every other <c>declare</c> declaration, in particular
/// <c>declare default collation</c> and <c>declare default order</c>, which belong to the setters.
/// </summary>
internal sealed class NamespaceDeclarationParser : IPrologDeclarationParser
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

        // XQuery 4.0: "fixed" precedes "default" only.
        var isFixed = cursor.Level >= XQueryVersion.V40 && cursor.TryReadWord("fixed");
        if (!isFixed && cursor.TryReadWord("namespace"))
        {
            var prefix = PrologReader.ReadNcName(cursor);
            PrologReader.Expect(cursor, '=');
            var namespaceName = PrologReader.ReadUriLiteral(cursor, out _);
            cursor.ExpectSeparator();
            declaration = new NamespaceDeclaration(
                new SourceSpan(start, cursor.Position - start),
                prefix,
                namespaceName
            );
            return true;
        }

        if (!cursor.TryReadWord("default"))
        {
            return false;
        }

        DefaultNamespaceKind kind;
        if (cursor.TryReadWord("element"))
        {
            kind = DefaultNamespaceKind.Element;
        }
        else if (cursor.TryReadWord("function"))
        {
            kind = DefaultNamespaceKind.Function;
        }
        else
        {
            return false;
        }

        PrologReader.ExpectKeyword(cursor, "namespace");
        var name = PrologReader.ReadUriLiteral(cursor, out _);
        cursor.ExpectSeparator();
        declaration = new DefaultNamespaceDeclaration(
            new SourceSpan(start, cursor.Position - start),
            kind,
            name,
            isFixed
        );
        return true;
    }
}
