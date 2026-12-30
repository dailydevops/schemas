namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Parses <c>declare decimal-format</c> and <c>declare default decimal-format</c>; every other declaration is declined.</summary>
internal sealed class DecimalFormatDeclarationParser : IPrologDeclarationParser
{
    // The property names of XQuery 3.0.
    private static readonly string[] PropertyNames =
    [
        "decimal-separator",
        "grouping-separator",
        "infinity",
        "minus-sign",
        "NaN",
        "percent",
        "per-mille",
        "zero-digit",
        "digit",
        "pattern-separator",
    ];

    // The property that XQuery 3.1 adds.
    private const string ExponentSeparator = "exponent-separator";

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

        var isDefault = cursor.TryReadWord("default");
        if (!cursor.TryReadWord("decimal-format"))
        {
            return false;
        }

        var prefix = string.Empty;
        var local = string.Empty;
        string? namespaceName = null;
        var nameSpan = new SourceSpan(cursor.Position, 0);
        if (!isDefault)
        {
            local = PrologReader.ReadEQName(cursor, out nameSpan, out prefix, out namespaceName);
        }

        var properties = new List<DecimalFormatProperty>();
        while (true)
        {
            cursor.SkipBlanks();
            if (cursor.AtEnd || cursor.Text[cursor.Position] == ';')
            {
                break;
            }

            var propertyStart = cursor.Position;
            var name = PrologReader.ReadNcName(cursor);
            if (
                System.Array.IndexOf(PropertyNames, name) < 0
                && !(cursor.Level >= XQueryVersion.V31 && name == ExponentSeparator)
            )
            {
                throw cursor.Failure($"'{name}' is not a property of a decimal format.", propertyStart);
            }

            PrologReader.Expect(cursor, '=');
            var value = cursor.ReadStringLiteral();
            properties.Add(
                new DecimalFormatProperty(name, value, new SourceSpan(propertyStart, cursor.Position - propertyStart))
            );
        }

        cursor.ExpectSeparator();
        declaration = new DecimalFormatDeclaration(
            new SourceSpan(start, cursor.Position - start),
            isDefault,
            prefix,
            local,
            namespaceName,
            nameSpan,
            properties,
            cursor.Level >= XQueryVersion.V31,
            cursor.Level >= XQueryVersion.V40
        );
        return true;
    }
}
