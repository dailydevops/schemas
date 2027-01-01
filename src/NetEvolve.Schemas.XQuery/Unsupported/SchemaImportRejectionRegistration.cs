namespace NetEvolve.Schemas.XQuery.Unsupported;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the rejection of the schema import (XQuery 1.0, section 4.12; decision D5 of #2292): the engine has no schema import
/// feature, so a well-formed <c>import schema</c> declaration of a prolog is the static error XQST0009.
/// </summary>
/// <remarks>
/// The declaration is read as the grammar has it, <c>import schema (namespace NCName = | default element namespace)? URILiteral (at URILiteral (, URILiteral)*)? ;</c>,
/// so that a syntax error (XPST0003) wins over the missing feature, as the QT3 cases expect. The target namespace and the location hints are URI literals, so a value outside the lexical space of <c>xs:anyURI</c> is XQST0046. Two errors of the declaration itself come first: a prefix bound to
/// the empty namespace (XQST0057) and a prefix of <c>xml</c> or <c>xmlns</c> (XQST0070).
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
            var start = cursor.Position;
            if (!cursor.TryReadWord("import") || !cursor.TryReadWord("schema"))
            {
                return false;
            }

            var prefix = ReadPrefix(cursor);
            var isDefault = prefix is null && IsDefaultForm(cursor, start);
            var target = PrologReader.ReadUriLiteral(cursor, out var targetSpan);
            var hints = new System.Collections.Generic.List<string>();
            if (cursor.TryReadWord("at"))
            {
                hints.Add(PrologReader.ReadUriLiteral(cursor, out _));
                while (IsComma(cursor))
                {
                    hints.Add(PrologReader.ReadUriLiteral(cursor, out _));
                }
            }

            cursor.ExpectSeparator();
            var location = new SourceSpan(start, cursor.Position - start);
            if (prefix is "xml" or "xmlns")
            {
                throw XQueryErrors.CreateException(
                    "XQST0070",
                    $"The prefix '{prefix}' cannot be bound by a schema import.",
                    location.Offset,
                    location.Length
                );
            }

            if (prefix is not null && target.Length == 0)
            {
                throw XQueryErrors.CreateException(
                    "XQST0057",
                    $"The schema import of the prefix '{prefix}' has no target namespace.",
                    targetSpan.Offset,
                    targetSpan.Length
                );
            }

            if (cursor.SchemaResolver is { } resolver)
            {
                Resolve(resolver, target, hints, location);
                declaration = new SchemaImportDeclaration(location, prefix, isDefault, target);
                return true;
            }

            throw XQueryErrors.CreateException(
                "XQST0009",
                "This processor does not support the schema import feature, so a schema import is not allowed.",
                location.Offset,
                location.Length
            );
        }

        // The form is known from the text between the keywords and the URI literal.
        private static bool IsDefaultForm(PrologCursor cursor, int start)
        {
            var text = cursor.Text.AsSpan(start, cursor.Position - start);
            return text.IndexOf("default".AsSpan(), StringComparison.Ordinal) >= 0;
        }

        // Every hint is asked in order; an import without hints asks once. No document at all is XQST0059.
        private static void Resolve(
            BoundSchemaResolver resolver,
            string target,
            System.Collections.Generic.List<string> hints,
            SourceSpan location
        )
        {
            var found = false;
            string? kept = null;
            if (hints.Count == 0)
            {
                found = resolver.TryResolve(target, null, out kept);
            }
            else
            {
                foreach (var hint in hints)
                {
                    if (resolver.TryResolve(target, hint, out var text))
                    {
                        found = true;
                        kept ??= text;
                    }
                }
            }

            // The first document of the declaration is the schema of the import; the other hints name alternatives for the same namespace.
            if (kept is not null && !resolver.Keep(kept, target).MatchesImport && resolver.Imports.CompilesTypes)
            {
                // The types of the query come from the document, so a document for another namespace is a static error here; without the opt-in to types it is one when validate runs.
                throw XQueryErrors.CreateException(
                    "XQST0059",
                    $"The schema that the resolver found for the namespace '{target}' is not a schema for that namespace.",
                    location.Offset,
                    location.Length
                );
            }

            if (!found)
            {
                throw XQueryErrors.CreateException(
                    "XQST0059",
                    $"The resolver found no schema for the namespace '{target}'.",
                    location.Offset,
                    location.Length
                );
            }
        }

        // SchemaPrefix ::= ("namespace" NCName "=") | ("default" "element" "namespace"); the prefix, or null for the other forms.
        private static string? ReadPrefix(PrologCursor cursor)
        {
            if (cursor.TryReadWord("default"))
            {
                if (!cursor.TryReadWord("element") || !cursor.TryReadWord("namespace"))
                {
                    throw cursor.Failure("'default' is followed by 'element namespace'.", cursor.Position);
                }

                return null;
            }

            if (!cursor.TryReadWord("namespace"))
            {
                return null;
            }

            var name = cursor.PeekWord();
            if (!IsNCName(name))
            {
                cursor.SkipBlanks();
                throw cursor.Failure("A prefix is an NCName.", cursor.Position);
            }

            _ = cursor.TryReadWord(name);
            cursor.SkipBlanks();
            if (cursor.AtEnd || cursor.Text[cursor.Position] != '=')
            {
                throw cursor.Failure("The prefix is followed by '='.", cursor.Position);
            }

            cursor.Reset(cursor.Position + 1);
            return name;
        }

        private static bool IsComma(PrologCursor cursor)
        {
            cursor.SkipBlanks();
            if (cursor.AtEnd || cursor.Text[cursor.Position] != ',')
            {
                return false;
            }

            cursor.Reset(cursor.Position + 1);
            return true;
        }

        private static bool IsNCName(string name)
        {
            if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
            {
                return false;
            }

            foreach (var c in name)
            {
                if (c == ':')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
