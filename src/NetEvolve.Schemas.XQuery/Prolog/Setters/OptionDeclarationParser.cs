namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Parses <c>declare option</c>.</summary>
internal sealed class OptionDeclarationParser : IPrologDeclarationParser
{
    /// <inheritdoc/>
    public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
    {
        declaration = null;
        cursor.SkipBlanks();
        var start = cursor.Position;
        if (!cursor.TryReadWord("declare") || !cursor.TryReadWord("option"))
        {
            return false;
        }

        var local = PrologReader.ReadEQName(cursor, out var nameSpan, out var prefix, out var namespaceUri);
        var value = cursor.ReadStringLiteral();
        cursor.ExpectSeparator();
        declaration = new OptionDeclaration(
            new SourceSpan(start, cursor.Position - start),
            prefix,
            local,
            value,
            nameSpan,
            namespaceUri
        );
        return true;
    }
}
