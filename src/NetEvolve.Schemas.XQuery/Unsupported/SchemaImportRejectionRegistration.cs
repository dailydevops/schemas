namespace NetEvolve.Schemas.XQuery.Unsupported;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the rejection of the schema import (XQuery 1.0, section 4.12; decision D5 of #2292): the engine has no schema import
/// feature, so every <c>import schema</c> declaration of a prolog is the static error XQST0009.
/// </summary>
/// <remarks>
/// The declaration is recognized by its two keywords and the form that follows: a string literal, <see langword="namespace"/>, or <see langword="default"/>. The rest of the
/// declaration is not read, because no remainder makes it valid. Anything else after <c>import schema</c> is declined and fails in the query body as a syntax error.
/// </remarks>
internal static class SchemaImportRejectionRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder => builder.Add(new SchemaImportParser()));
#pragma warning restore CA2255

    private sealed class SchemaImportParser : IPrologDeclarationParser
    {
        public bool TryParse(PrologCursor cursor, out PrologDeclaration? declaration)
        {
            declaration = null;
            if (!cursor.TryReadWord("import") || !cursor.TryReadWord("schema"))
            {
                return false;
            }

            cursor.SkipBlanks();
            var at = cursor.Position;
            var startsDeclaration =
                (at < cursor.Text.Length && cursor.Text[at] is '"' or '\'')
                || cursor.PeekWord() is "namespace" or "default";
            if (!startsDeclaration)
            {
                return false;
            }

            throw XQueryErrors.CreateException(
                "XQST0009",
                "This processor does not support the schema import feature, so a schema import is not allowed.",
                at,
                0
            );
        }
    }
}
