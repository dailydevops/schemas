namespace NetEvolve.Schemas.XQuery.Syntax;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Setters;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// Parses a main module of XQuery 1.0 (section 4.2): an optional version declaration, the prolog declarations that registered parsers
/// take, and the query body, which the XPath 2.0 parser reads with the registered handlers.
/// </summary>
/// <remarks>
/// Limitation: the prolog is empty until a feature registers a declaration parser; an unregistered <c>declare</c> or <c>import</c> declaration is
/// then read as the body and fails there with XPST0003. A module declaration (a library module) is not a main module and is not read.
/// </remarks>
internal static class XQueryParser
{
    private const string SupportedVersion = "1.0";

    /// <summary>Parses a main module without throwing for a query that is not valid.</summary>
    /// <param name="text">The query text.</param>
    /// <param name="module">The module when the query is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The diagnostic when the query is not valid.</param>
    /// <param name="maxNestingDepth">The deepest nesting of expressions accepted, as the static context configures it.</param>
    /// <param name="context">The static context of the caller, <see langword="null"/> for <see cref="XPathStaticContext.Default"/>; the prolog is applied on top of it.</param>
    /// <returns><see langword="true"/> when the query is valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static bool TryParse(
        string text,
        out XQueryMainModule? module,
        out XPathDiagnostic diagnostic,
        int maxNestingDepth = XPathParser.MaxNestingDepth,
        XPathStaticContext? context = null
    )
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            var cursor = new PrologCursor(text, 0);
            var version = ReadVersionDeclaration(cursor);
            var prolog = ReadPrologDeclarations(cursor);

            // The prolog is checked and applied before the body is read, so that its static errors win over the errors of a body that needs features of other work packages.
            var caller = context ?? XPathStaticContext.Default;
            var host = caller.ToBuilder().WithUndeclaredNodeTypeNames().Build();
            DirectConstructorSettings.Copy(caller, host);
            var applied = PrologProcessor.Process(prolog, host);
            var variables = GlobalVariables.Declare(prolog, applied.StaticContext);

            // The functions are declared before the body is read, so that their static errors win, and the calls of the module resolve them through the context.
            var functions = UserFunctions.Declare(prolog, applied.StaticContext);
            var moduleContext = applied.StaticContext;
            if (functions is not null)
            {
                moduleContext = moduleContext.ToBuilder().WithFunctionResolver(functions).Build();
                DirectConstructorSettings.Copy(applied.StaticContext, moduleContext);
            }

            cursor.SkipBlanks();

            if (
                !XPathParser.TryParseAt(
                    text.AsSpan(),
                    cursor.Position,
                    XPathVersion.V20,
                    maxNestingDepth,
                    new XQueryParserExtension(),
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

    // VersionDecl ::= "xquery" "version" StringLiteral ("encoding" StringLiteral)? Separator. The declaration is read whole first, so that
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

        // XQuery 1.0 has no declaration without a version; "encoding" first is a syntax error.
        if (!cursor.TryReadWord("version"))
        {
            throw cursor.Failure("The version declaration of XQuery 1.0 starts with 'version'.", cursor.Position);
        }

        var version = cursor.ReadStringLiteral(out var versionSpan);
        string? encoding = null;
        var encodingSpan = default(SourceSpan);
        if (cursor.TryReadWord("encoding"))
        {
            encoding = cursor.ReadStringLiteral(out encodingSpan);
        }

        cursor.ExpectSeparator();

        if (!string.Equals(version, SupportedVersion, StringComparison.Ordinal))
        {
            throw XQueryErrors.CreateException(
                XQueryErrorCodes.UnsupportedVersion,
                $"The version '{version}' is not supported; this processor supports XQuery {SupportedVersion}.",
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
        var parsers = XQueryExtensions.PrologDeclarationParsers.Items;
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
