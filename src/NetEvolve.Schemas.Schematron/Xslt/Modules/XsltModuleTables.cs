namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Library.Formatting;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;

/// <summary>The tables that the declarations of all modules merge into, after the import precedence was applied.</summary>
internal sealed class XsltModuleTables
{
    internal XsltModuleTables(
        XsltFunctionTable functions,
        XsltGlobalTable globals,
        XsltKeyTable keys,
        XsltDecimalFormatTable decimalFormats,
        IReadOnlyDictionary<int, XsltGlobalContent>? globalContents = null,
        XsltWhitespaceTable? whitespace = null,
        XsltGlobalContextItemDeclaration? globalContextItem = null,
        XsltAccumulatorTable? accumulators = null,
        XsltTemplateTable? templates = null,
        IReadOnlyDictionary<string, XsltWhitespaceTable>? packageWhitespace = null
    )
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(decimalFormats);

        Functions = functions;
        Globals = globals;
        Keys = keys;
        DecimalFormats = decimalFormats;
        GlobalContents = globalContents ?? new Dictionary<int, XsltGlobalContent>();
        Whitespace = whitespace ?? XsltWhitespaceTable.Empty;
        GlobalContextItem = globalContextItem;
        Accumulators = accumulators ?? XsltAccumulatorTable.Empty;
        Templates = templates ?? XsltTemplateTable.Empty;
        PackageWhitespace = packageWhitespace ?? new Dictionary<string, XsltWhitespaceTable>();
    }

    /// <summary>Gets the stylesheet functions by expanded name and arity.</summary>
    internal XsltFunctionTable Functions { get; }

    /// <summary>Gets the named templates by expanded name, with the import precedence applied.</summary>
    internal XsltTemplateTable Templates { get; }

    /// <summary>Gets the global variables and parameters.</summary>
    internal XsltGlobalTable Globals { get; }

    /// <summary>Gets the accumulators, merged by name with the import precedence applied.</summary>
    internal XsltAccumulatorTable Accumulators { get; }

    /// <summary>Gets the key declarations.</summary>
    internal XsltKeyTable Keys { get; }

    /// <summary>Gets the compiled sequence constructors of the globals that have one, by the slot of the global (#1160).</summary>
    internal IReadOnlyDictionary<int, XsltGlobalContent> GlobalContents { get; }

    /// <summary>Gets the whitespace declarations, merged with the import precedence applied.</summary>
    internal XsltWhitespaceTable Whitespace { get; }

    /// <summary>Gets the whitespace declarations of each used package by package, which apply to the documents that the package loads only (#2344).</summary>
    internal IReadOnlyDictionary<string, XsltWhitespaceTable> PackageWhitespace { get; }

    /// <summary>Gets the <c>xsl:global-context-item</c> declaration, or <see langword="null"/> when the modules have none.</summary>
    internal XsltGlobalContextItemDeclaration? GlobalContextItem { get; }

    /// <summary>Gets the decimal formats, merged by name with the import precedence applied.</summary>
    internal XsltDecimalFormatTable DecimalFormats { get; }
}
