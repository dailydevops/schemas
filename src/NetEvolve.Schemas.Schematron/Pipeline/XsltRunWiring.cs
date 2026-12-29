namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Threading;
using NetEvolve.Schemas.Schematron.Bindings.Xslt1;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// Gives a run of compiled XSLT declarations the components that execute them: the function caller and host, the accumulators, the
/// template caller, the whitespace filter of loaded documents, the key provider, and the decimal formats. A Schematron validation and a
/// stylesheet run (<c>fn:transform</c>) share it, so the two cannot drift apart.
/// </summary>
internal static class XsltRunWiring
{
    /// <summary>Attaches the components to the run.</summary>
    /// <param name="xsltTables">The compiled declarations, or <see langword="null"/> for a run without any.</param>
    /// <param name="run">The run.</param>
    /// <param name="binder">The binder of the slots of the run.</param>
    /// <param name="matcher">The pattern matcher of the build.</param>
    /// <param name="binding">The binding of the build.</param>
    /// <param name="assertions"><see langword="true"/> to evaluate <c>xsl:assert</c>.</param>
    /// <param name="messages">The sink of <c>xsl:message</c>; <see langword="null"/> drops the messages.</param>
    /// <param name="warn">Receives a recoverable error of the templates (XTRE0540); <see langword="null"/> drops it.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <param name="dynamic">What the EXSLT Dynamic functions need (#68), or <see langword="null"/> when the build has none.</param>
    internal static void Attach(
        XsltModuleTables? xsltTables,
        IQueryRun run,
        SlotBinder binder,
        IPatternMatcher matcher,
        IQueryBinding binding,
        bool assertions,
        IXsltMessageSink? messages,
        Action<SchematronProblem>? warn,
        CancellationToken cancellationToken,
        DynamicFunctionHost? dynamic = null
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var callDepth = new XsltCallDepth();
        if (xsltTables is { } tables && run is IXsltFunctionRun functionRun)
        {
            // The slots of the functions lie above every slot of the plan, so the run grows its slot table on the first bind.
            var caller = new XsltFunctionCaller(
                functionRun,
                binder,
                new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
                cancellationToken,
                messages: messages,
                depth: callDepth
            );
            var host = new XsltFunctionHost(tables.Functions, caller, functionRun);
            if (tables.Accumulators.Count > 0)
            {
                // One provider per run: its values belong to the documents of this run.
                host.Accumulators = new XsltAccumulatorProvider(
                    tables.Accumulators,
                    matcher,
                    functionRun,
                    binder,
                    new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
                    callDepth,
                    cancellationToken
                )
                {
                    Messages = messages,
                };
            }

            // Always present, so that xsl:apply-templates runs the built-in rules also in a schema without a template. A recoverable
            // error of the templates (XTRE0540) is a warning issue and does not fail the run.
            host.Templates = new XsltTemplateCaller(tables.Templates, functionRun, binder, depth: callDepth)
            {
                Warn = warn,
                Xslt4 = QueryBindingNames.IsXslt4(binding.Name),
            };
            host.Dynamic = dynamic;
            functionRun.FunctionCalls = host;
        }

        if (xsltTables is null && dynamic is not null && run is IXsltFunctionRun dynamicRun)
        {
            // No stylesheet declarations, so no function host: the EXSLT dynamic functions find their state in a host of their own (#68).
            dynamicRun.FunctionCalls = new DynamicRunHost(dynamic, dynamicRun);
        }

        if (xsltTables is { } documentStripping && run is IXsltFunctionRun documentRun && HasStrip(documentStripping))
        {
            // Documents of document() and doc() get the declarations of the package that loads them (the stylesheet itself outside a package),
            // once per URI and package: the declarations of a used package are local to it (#1531, #2344).
            documentRun.DocumentFilter = loaded =>
            {
                var table =
                    callDepth.Owner.Length == 0 ? documentStripping.Whitespace
                    : documentStripping.PackageWhitespace.TryGetValue(callDepth.Owner, out var own) ? own
                    : XsltWhitespaceTable.Empty;
                return table.HasStrip ? XsltWhitespaceStripper.Strip(loaded, table) : loaded;
            };
            documentRun.DocumentScope = () => callDepth.Owner;
        }

        if (xsltTables is { Keys.Count: > 0 } keyTables && run is IXsltFunctionRun keyRun)
        {
            // One provider per run: its indexes belong to the documents of this run.
            keyRun.Keys = new XsltKeyProvider(
                keyTables.Keys,
                matcher,
                run,
                binder,
                new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
                messages,
                binding is XPath10QueryBinding or CompilingBinding { IsXPath10Compatible: true },
                QueryBindingNames.IsXslt4(binding.Name),
                callDepth,
                cancellationToken
            );
        }

        if (xsltTables is { DecimalFormats.Count: > 0 } formatTables && run is IXsltFunctionRun formatRun)
        {
            formatRun.DecimalFormats = formatTables.DecimalFormats.ScopedBy(callDepth);
        }

        if (assertions && run is IXsltFunctionRun assertionRun)
        {
            assertionRun.XsltAssertions = true;
        }
    }

    private static bool HasStrip(XsltModuleTables tables)
    {
        if (tables.Whitespace.HasStrip)
        {
            return true;
        }

        foreach (var package in tables.PackageWhitespace.Values)
        {
            if (package.HasStrip)
            {
                return true;
            }
        }

        return false;
    }
}
