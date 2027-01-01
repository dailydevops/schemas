namespace NetEvolve.Schemas.XQuery.Syntax;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Prolog.Setters;
using NetEvolve.Schemas.XQuery.Prolog.Types;
using NetEvolve.Schemas.XQuery.Prolog.Types.Records;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// Parses a main module of XQuery 1.0 (section 4.2): an optional version declaration, the prolog declarations that registered parsers
/// take, and the query body, which the XPath parser of the language level reads with the registered handlers. The level is the XPath version of the
/// static context: XPath 2.0 for XQuery 1.0, XPath 3.0 for XQuery 3.0.
/// </summary>
/// <remarks>
/// Limitation: the prolog is empty until a feature registers a declaration parser; an unregistered <c>declare</c> or <c>import</c> declaration is
/// then read as the body and fails there with XPST0003. A module declaration (a library module) is not a main module and is not read.
/// </remarks>
internal static class XQueryParser
{
    /// <summary>Parses a main module without throwing for a query that is not valid.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="module">The module when the query is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The diagnostic when the query is not valid.</param>
    /// <param name="maxNestingDepth">The deepest nesting of expressions accepted, as the static context configures it.</param>
    /// <param name="context">The static context of the caller, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>; the prolog is applied on top of it.</param>
    /// <param name="schemaResolver">The resolver of <c>import schema</c>, <see langword="null"/> when the host did not opt in to schema awareness.</param>
    /// <returns><see langword="true"/> when the query is valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static bool TryParse(
        string text,
        out XQueryMainModule? module,
        out XPathDiagnostic diagnostic,
        int maxNestingDepth = XPathParser.MaxNestingDepth,
        XPathStaticContext? context = null,
        BoundSchemaResolver? schemaResolver = null
    )
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            var caller = context ?? XPathStaticContext.Default;
            var level = LanguageLevel.Of(caller.Version);
            var cursor = new PrologCursor(text, 0, level, schemaResolver);
            var version = ReadVersionDeclaration(cursor);
            var prolog = ReadPrologDeclarations(cursor);

            // The prolog is checked and applied before the body is read, so that its static errors win over the errors of a body that needs features of other work packages.
            var hostBuilder = caller
                .ToBuilder()
                .WithUndeclaredNodeTypeNames()
                .WithErrorPositions(PositionsOf(level, null, text));
            if (schemaResolver is { } schemas && CompileImportedTypes(prolog, schemas) is { } typed)
            {
                // The types of the imported documents are in scope of this module only; the caller keeps its own context for the modules it links.
                _ = hostBuilder.WithSchemaProvider(typed.TypeProvider);
            }

            var host = hostBuilder.Build();
            DirectConstructorSettings.Copy(caller, host);
            var applied = PrologProcessor.Process(prolog, host);
            var variables = GlobalVariables.Declare(prolog, applied.StaticContext);

            // The functions are declared before the body is read, so that their static errors win, and the calls of the module resolve them through the context.
            var functions = UserFunctions.Declare(
                prolog,
                applied.StaticContext,
                bindTypes: CompleteTypes(applied.StaticContext)
            );
            DecimalFormatTable.Assign(applied.Settings.DecimalFormats, variables, functions);
            CheckConstructors(applied.StaticContext, functions);
            var moduleContext = applied.StaticContext;
            var resolver = RecordConstructorResolver.Wrap(DeclaredTypes.Of(moduleContext), functions);
            if (resolver is not null)
            {
                moduleContext = moduleContext.ToBuilder().WithFunctionResolver(resolver).Build();
                DirectConstructorSettings.Copy(applied.StaticContext, moduleContext);
            }

            cursor.SkipBlanks();

            if (
                !XPathParser.TryParseAt(
                    text.AsSpan(),
                    cursor.Position,
                    level.ToXPath(),
                    maxNestingDepth,
                    new XQueryParserExtension(level, schemaResolver),
                    out var body,
                    out var end,
                    out diagnostic
                )
            )
            {
                module = null;
                return false;
            }

            if (end < text.Length)
            {
                throw cursor.Failure("The query body ends before the end of the query.", end);
            }

            AnnotationWalker.Check(body, applied.StaticContext);

            module = new XQueryMainModule(
                version,
                prolog,
                body!,
                moduleContext,
                applied.Settings,
                variables,
                functions
            );
            diagnostic = default;
            return true;
        }
        catch (XPathException exception)
        {
            module = null;
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    /// <summary>Parses a library module (section 4.2) without throwing for a text that is not valid.</summary>
    /// <param name="text">The module text.</param>
    /// <param name="location">The identity of the module as the resolver named it; an absolute URI is the base URI of the module.</param>
    /// <param name="context">The static context of the host; the prolog of the module is applied on top of it, never the prolog of an importer.</param>
    /// <param name="module">The module when the text is a valid library module.</param>
    /// <param name="diagnostic">The diagnostic when the text starts as a library module and is not valid.</param>
    /// <returns>
    /// <see langword="true"/> when the text is a valid library module; <see langword="false"/> otherwise, where an empty <paramref name="diagnostic"/> means
    /// that the text is no library module at all (it has no module declaration).
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static bool TryParseLibrary(
        string text,
        string location,
        XPathStaticContext context,
        out XQueryLibraryModule? module,
        out XPathDiagnostic diagnostic
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(context);

        module = null;
        diagnostic = default;
        try
        {
            var cursor = new PrologCursor(text, 0, LanguageLevel.Of(context.Version));
            var version = ReadVersionDeclaration(cursor);
            cursor.SkipBlanks();
            var start = cursor.Position;
            if (!cursor.TryReadWord("module") || cursor.PeekWord() != "namespace")
            {
                return false;
            }

            _ = cursor.TryReadWord("namespace");
            var prefix = PrologReader.ReadNcName(cursor);
            PrologReader.Expect(cursor, '=');
            var target = PrologReader.ReadUriLiteral(cursor, out var targetSpan);
            cursor.ExpectSeparator();
            var header = new SourceSpan(start, cursor.Position - start);
            if (target.Length == 0)
            {
                throw XQueryErrors.CreateException(
                    ModuleErrorCodes.EmptyTargetNamespace,
                    "The target namespace of a module declaration is not empty.",
                    targetSpan.Offset,
                    targetSpan.Length
                );
            }

            // The module declaration binds its prefix like a namespace declaration, so that the checks of the prolog see it.
            var prolog = new List<PrologDeclaration>
            {
                new Prolog.Namespaces.NamespaceDeclaration(header, prefix, target, isModuleDeclaration: true),
            };
            prolog.AddRange(ReadPrologDeclarations(cursor));
            if (!cursor.AtEnd)
            {
                cursor.SkipBlanks();
                throw cursor.Failure("A library module has no query body.", cursor.Position);
            }

            var applied = PrologProcessor.Process(
                prolog,
                ModuleContext(context, location, PositionsOf(LanguageLevel.Of(context.Version), location, text))
            );
            var variables = GlobalVariables.Declare(prolog, applied.StaticContext, target);
            var functions = UserFunctions.Declare(
                prolog,
                applied.StaticContext,
                target,
                bindTypes: CompleteTypes(applied.StaticContext)
            );
            DecimalFormatTable.Assign(applied.Settings.DecimalFormats, variables, functions);
            CheckConstructors(applied.StaticContext, functions);
            module = new XQueryLibraryModule(
                text,
                location,
                version,
                prefix,
                target,
                prolog,
                applied.StaticContext,
                applied.Settings,
                variables,
                functions
            );
            return true;
        }
        catch (XPathException exception)
        {
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    // The documents that the host resolver returned are compiled on their own by the validator that the host opted in with; nothing else is loaded.
    private static IXPathTypedSchema? CompileImportedTypes(
        IReadOnlyList<PrologDeclaration> prolog,
        BoundSchemaResolver schemas
    )
    {
        if (!schemas.Imports.CompilesTypes || schemas.Imports.Documents.Count == 0)
        {
            return null;
        }

        if (!schemas.Imports.Compile(schemas.Token))
        {
            SourceSpan? location = null;
            foreach (var declaration in prolog)
            {
                if (declaration is SchemaImportDeclaration)
                {
                    location = declaration.Location;
                }
            }

            throw XQueryErrors.CreateException(
                "XQST0059",
                "The imported schema documents cannot be compiled on their own.",
                location?.Offset ?? 0,
                location?.Length ?? 0
            );
        }

        return schemas.Imports.Compiled;
    }

    // A module without imports has its whole type table now, so the names of its signatures bind at once; a module that imports another waits for the link.
    private static bool CompleteTypes(XPathStaticContext context)
    {
        if (DeclaredTypes.Of(context) is not { } table)
        {
            return true;
        }

        if (table.HasImports)
        {
            return false;
        }

        table.Link([]);
        table.Check();
        return true;
    }

    // A record type declares constructor functions, which may not overlap the functions of the module; a module that imports another checks this at the link.
    private static void CheckConstructors(XPathStaticContext context, UserFunctions? functions)
    {
        if (DeclaredTypes.Of(context) is { HasImports: false } table)
        {
            table.CheckConstructors(functions);
        }
    }

    // The base URI of a module is its location when that is an absolute URI.
    private static XPathStaticContext ModuleContext(
        XPathStaticContext context,
        string location,
        ErrorPositionSource? positions
    )
    {
        var builder = context.ToBuilder().WithErrorPositions(positions);
        if (PrologProcessor.HasScheme(location))
        {
            // The string overload: the base URI of a module has no length limit, unlike System.Uri on some runtimes.
#pragma warning disable CA2234
            _ = builder.WithBaseUri(location);
#pragma warning restore CA2234
        }

        var result = builder.Build();
        DirectConstructorSettings.Copy(context, result);
        return result;
    }

    // The levels that have the position variables of a catch clause record where an error was raised; the lower levels bind them empty and record nothing.
    private static ErrorPositionSource? PositionsOf(XQueryVersion level, string? location, string text) =>
        level >= XQueryVersion.V40
            ? new ErrorPositionSource(string.IsNullOrEmpty(location) ? null : location, text)
            : null;

    // VersionDecl ::= "xquery" "version" StringLiteral ("encoding" StringLiteral)? Separator, and from 3.0 on also "xquery" "encoding" StringLiteral. The declaration is read whole first, so that
    // a syntax error wins over a version or encoding error, as the QT3 cases expect.
    private static VersionDeclaration? ReadVersionDeclaration(PrologCursor cursor)
    {
        var start = cursor.Position;
        if (!cursor.TryReadWord("xquery"))
        {
            return null;
        }

        var next = cursor.PeekWord();
        if (next is not ("version" or "encoding"))
        {
            // `xquery` is a name test of the body.
            cursor.Reset(start);
            return null;
        }

        cursor.SkipBlanks();
        var begin = start;
        while (begin < cursor.Text.Length && char.IsWhiteSpace(cursor.Text[begin]))
        {
            begin++;
        }

        string? version = null;
        var versionSpan = default(SourceSpan);
        if (cursor.TryReadWord("version"))
        {
            version = cursor.ReadStringLiteral(out versionSpan);
        }
        else if (cursor.Level == XQueryVersion.V10)
        {
            // XQuery 1.0 has no declaration without a version; "encoding" first is a syntax error.
            throw cursor.Failure("The version declaration of XQuery 1.0 starts with 'version'.", cursor.Position);
        }

        string? encoding = null;
        var encodingSpan = default(SourceSpan);
        if (cursor.TryReadWord("encoding"))
        {
            encoding = cursor.ReadStringLiteral(out encodingSpan);
        }

        cursor.ExpectSeparator();

        // A processor of a level accepts a module of every lower version as well.
        if (
            version is not (null or "1.0")
            && !(version == "3.0" && cursor.Level >= XQueryVersion.V30)
            && !(version == "3.1" && cursor.Level >= XQueryVersion.V31)
            && !(version == "4.0" && cursor.Level >= XQueryVersion.V40)
        )
        {
            throw XQueryErrors.CreateException(
                XQueryErrorCodes.UnsupportedVersion,
                $"The version '{version}' is not supported under this language level.",
                versionSpan.Offset,
                versionSpan.Length
            );
        }

        if (encoding is not null && !IsEncName(encoding))
        {
            throw XQueryErrors.CreateException(
                XQueryErrorCodes.UnsupportedEncoding,
                $"The encoding name '{encoding}' is not valid.",
                encodingSpan.Offset,
                encodingSpan.Length
            );
        }

        return new VersionDeclaration(new SourceSpan(begin, cursor.Position - begin), version, encoding);
    }

    // EncName ::= [A-Za-z] ([A-Za-z0-9._] | '-')*
    private static bool IsEncName(string name)
    {
        if (name.Length == 0 || !IsAsciiLetter(name[0]))
        {
            return false;
        }

        foreach (var c in name)
        {
            if (!IsAsciiLetter(c) && c is not (>= '0' and <= '9') && c is not ('.' or '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAsciiLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    // Each declaration starts with `declare` or `import`; a parser that does not know the words after it declines, and the cursor goes back.
    private static List<PrologDeclaration> ReadPrologDeclarations(PrologCursor cursor)
    {
        var declarations = new List<PrologDeclaration>();
        var parsers = XQueryExtensions.PrologDeclarationParsers.For(cursor.Level);
        while (parsers.Count > 0 && cursor.PeekWord() is "declare" or "import")
        {
            var start = cursor.Position;
            PrologDeclaration? declaration = null;
            foreach (var parser in parsers)
            {
                cursor.Reset(start);
                if (parser.TryParse(cursor, out declaration))
                {
                    break;
                }

                declaration = null;
            }

            if (declaration is null)
            {
                cursor.Reset(start);
                break;
            }

            declarations.Add(declaration);
        }

        return declarations;
    }
}
