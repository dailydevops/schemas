namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Parses <c>import module</c>: <c>"import" "module" ("namespace" NCName "=")? URILiteral ("at" URILiteral ("," URILiteral)*)? Separator</c>. It declines
/// every other <c>import</c> declaration, in particular <c>import schema</c>, which the schema rejection reads.
/// </summary>
internal sealed class ModuleImportParser : IPrologDeclarationParser
{
    /// <inheritdoc/>
    public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
    {
        declaration = null;
        cursor.SkipBlanks();
        var start = cursor.Position;
        if (!cursor.TryReadWord("import") || !cursor.TryReadWord("module"))
        {
            return false;
        }

        string? prefix = null;
        if (cursor.TryReadWord("namespace"))
        {
            prefix = PrologReader.ReadNcName(cursor);
            PrologReader.Expect(cursor, '=');
        }

        var target = PrologReader.ReadUriLiteral(cursor, out var targetSpan);
        var hints = new List<string>();
        if (cursor.TryReadWord("at"))
        {
            hints.Add(PrologReader.ReadUriLiteral(cursor, out _));
            while (TryReadComma(cursor))
            {
                hints.Add(PrologReader.ReadUriLiteral(cursor, out _));
            }
        }

        cursor.ExpectSeparator();

        // The declaration is read whole first, so that a syntax error wins over the empty namespace.
        if (target.Length == 0)
        {
            throw XQueryErrors.CreateException(
                ModuleErrorCodes.EmptyTargetNamespace,
                "The target namespace of a module import is not empty.",
                targetSpan.Offset,
                targetSpan.Length
            );
        }

        declaration = new ModuleImportDeclaration(
            new SourceSpan(start, cursor.Position - start),
            prefix,
            target,
            hints
        );
        return true;
    }

    private static bool TryReadComma(PrologCursor cursor)
    {
        cursor.SkipBlanks();
        if (cursor.AtEnd || cursor.Text[cursor.Position] != ',')
        {
            return false;
        }

        cursor.Reset(cursor.Position + 1);
        return true;
    }
}
