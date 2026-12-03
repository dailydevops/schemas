namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.Xslt1;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Results.Mapping;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// One validation call of a compiled schema (SCH-55, #311, design #150 EP-1): the instance is read into a tree, the run of the binding
/// is begun, every active pattern is evaluated in one pass over the tree, and the events go to the issue mapper first and to the caller
/// sink after it. The result is the issues the collector kept.
/// </summary>
/// <remarks>
/// <para>
/// The run owns everything that changes: the collector, the run of the binding with its variable values, the slot binder, and the
/// evaluators. The compiled schema is read and never written, so concurrent calls on one validator do not meet.
/// </para>
/// <para>
/// An instance that is not a tree gives the events <c>Begin</c>, <c>ErrorOccurred</c>, and <c>Finish</c> and one issue, and no rule runs
/// (design #137 AP-16). A schema without an active pattern gives <c>Begin</c>, an <c>ErrorOccurred</c> with
/// <see cref="SchematronDiagnosticCodes.NoActivePattern"/> and no issue, and <c>Finish</c>. The cancellation token ends the run with an
/// <see cref="OperationCanceledException"/> and no <c>Finish</c>.
/// </para>
/// </remarks>
internal static class ValidationRun
{
    // The longest message of a finding, in characters: the text node limit of the Xml package.
    private static readonly int MaxMessageLength = XmlReaderLimits.Default.MaxTextNodeLength;

    // Units of the run-wide evaluation budget (design #150 EP-16): one per visited node and per rule firing, shared with the XPath work budget. Not yet an option.
    private const long EvaluationBudgetUnits = 1_000_000_000;

    /// <summary>Validates an instance.</summary>
    /// <param name="program">The compiled schema.</param>
    /// <param name="sink">The caller sink, or <see langword="null"/> for none.</param>
    /// <param name="parameters">The external parameters of the builder.</param>
    /// <param name="source">The instance.</param>
    /// <param name="limits">The limits of the validator.</param>
    /// <param name="severityFilter">The allow-list of severities, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">The token of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    internal static ValidationResult Execute(
        CompiledProgram program,
        ISchematronReportSink? sink,
        IReadOnlyDictionary<string, string> parameters,
        in DocumentSource source,
        ValidationLimits limits,
        SeverityFilter? severityFilter,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(limits);

        var collector = new ValidationIssueCollector(limits);
        var events = new IssueMapper(collector, sink);
        var systemId = source.SystemId;
        Begin(program, events, systemId);
        var context = program.Contexts.Rent();
        try
        {
            return Run(
                program,
                context,
                collector,
                events,
                parameters,
                in source,
                limits,
                severityFilter,
                cancellationToken
            );
        }
        finally
        {
            program.Contexts.Return(context);
        }
    }

    private static ValidationResult Run(
        CompiledProgram program,
        ValidationContext context,
        ValidationIssueCollector collector,
        IssueMapper events,
        IReadOnlyDictionary<string, string> parameters,
        in DocumentSource source,
        ValidationLimits limits,
        SeverityFilter? severityFilter,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var systemId = source.SystemId;
        if (!InstanceReader.TryRead(in source, limits, context.Names, out var tree, out var failure))
        {
            Fail(collector, events, failure, systemId);
            return collector.ToResult();
        }

        if (program.XsltTables is { Whitespace.HasStrip: true } stripping)
        {
            // The rules and the keys see the source tree of the stylesheet, which is the tree without the stripped nodes (#36).
            // The original tree needs no release: it owns managed arrays and shares the name table, and the loader disposed its pooled buffers (#1541).
            tree = XsltWhitespaceStripper.Strip(tree, stripping.Whitespace);
        }

        var document = new XPathNode(tree.Document);
        if (
            program.XsltTables?.GlobalContextItem is { } contextItem
            && !contextItem.TryMatch(in document, out var mismatch)
        )
        {
            Fail(
                collector,
                events,
                new ValidationIssue(
                    mismatch.Code,
                    IssueSeverity.Error,
                    mismatch.Message,
                    mismatch.Location,
                    mismatch.Constraint
                ),
                systemId
            );
            return collector.ToResult();
        }

        using var run = program.Binding.BeginRun(program.Resources, cancellationToken);
        var problems = new EvaluationProblems(collector, events, systemId);
        var messages = new EvaluationMessages(collector);
        var embedded = new EmbeddedContent(context.Names)
        {
            GlobalContents = program.XsltTables?.GlobalContents,
            CancellationToken = cancellationToken,
        };
        var binder = new SlotBinder(program.Plan, run, new QueryFocus(document, 1, 1), problems, embedded);
        if (program.XsltTables is { } tables && run is IXsltFunctionRun functionRun)
        {
            // The slots of the functions lie above every slot of the plan, so the run grows its slot table on the first bind.
            var callDepth = new XsltCallDepth();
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
                    program.Matcher,
                    functionRun,
                    binder,
                    new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
                    cancellationToken
                );
            }

            // Always present, so that xsl:apply-templates runs the built-in rules also in a schema without a template. A recoverable
            // error of the templates (XTRE0540) is a warning issue and does not fail the run.
            host.Templates = new XsltTemplateCaller(tables.Templates, functionRun, binder, depth: callDepth)
            {
                Warn = warning =>
                    collector.Add(
                        new ValidationIssue(
                            warning.Code,
                            IssueSeverity.Warning,
                            warning.Message,
                            warning.Location,
                            warning.Constraint
                        )
                    ),
            };

            functionRun.FunctionCalls = host;
        }

        if (
            program.XsltTables is { Whitespace.HasStrip: true } documentStripping
            && run is IXsltFunctionRun documentRun
        )
        {
            // Documents of document() and doc() get the same declarations as the instance, once per URI (#1531).
            var whitespace = documentStripping.Whitespace;
            documentRun.DocumentFilter = loaded => XsltWhitespaceStripper.Strip(loaded, whitespace);
        }

        if (program.XsltTables is { Keys.Count: > 0 } keyTables && run is IXsltFunctionRun keyRun)
        {
            // One provider per run: its indexes belong to the documents of this run.
            keyRun.Keys = new XsltKeyProvider(
                keyTables.Keys,
                program.Matcher,
                run,
                binder,
                new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
                messages,
                program.Binding is XPath10QueryBinding or CompilingBinding { IsXPath10Compatible: true },
                cancellationToken
            );
        }

        if (program.XsltTables is { DecimalFormats.Count: > 0 } formatTables && run is IXsltFunctionRun formatRun)
        {
            formatRun.DecimalFormats = formatTables.DecimalFormats;
        }

        if (program.XsltAssertions && run is IXsltFunctionRun assertionRun)
        {
            assertionRun.XsltAssertions = true;
        }

        foreach (var parameter in parameters)
        {
            _ = binder.SetParameter(parameter.Key, parameter.Value);
        }

        using var assertions = new AssertionEvaluator(
            run,
            binder,
            events,
            problems,
            systemId,
            MaxMessageLength,
            embedded,
            severityFilter
        );
        var budget = new EvaluationBudget(EvaluationBudgetUnits);
        if (run is XPathQueryRun xpathRun)
        {
            // One budget for the run: the XPath evaluations charge the units that the pattern evaluator charges.
            xpathRun.WorkBudget = budget.Work;
        }

        var evaluator = new PatternEvaluator(
            program.Matcher,
            run,
            binder,
            assertions,
            events,
            problems,
            budget,
            cancellationToken,
            SubordinateDocumentsOf(program, run, context, limits, cancellationToken)
        );
        if (program.Plan.PhaseFrom is { } from && !TrySelectScope(from, run, binder, document, problems, evaluator))
        {
            events.Finish(default);
            return collector.ToResult();
        }

        var summary =
            program.Plan.PhaseWhen is { } when && !PhaseIsActive(when, run, binder, document, problems) ? default
            : program.Sets.Count == 0 ? NoActivePattern(events, systemId)
            : evaluator.Evaluate(program.Sets, document, program.Sets.Count > 1 ? program.Dispatch : null);
        events.Finish(in summary);
        return collector.ToResult();
    }

    // The loader of the documents attribute (#388), only when a pattern has one. It reads through the run when the run is a resolver, so
    // the documents of this loader and of doc() count against the same limits, and it applies the whitespace declarations of the instance.
    private static SubordinateDocuments? SubordinateDocumentsOf(
        CompiledProgram program,
        IQueryRun run,
        ValidationContext context,
        ValidationLimits limits,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var any = false;
        for (var i = 0; i < program.Sets.Count && !any; i++)
        {
            any = program.Sets[i].DocumentsQuery is not null;
        }

        if (!any)
        {
            return null;
        }

        Func<XmlDocumentTree, XmlDocumentTree>? filter = null;
        if (program.XsltTables is { Whitespace.HasStrip: true } stripping)
        {
            var whitespace = stripping.Whitespace;
            filter = loaded => XsltWhitespaceStripper.Strip(loaded, whitespace);
        }

        return new SubordinateDocuments(
            run as IResourceResolver ?? program.Resources.Resolver,
            limits,
            context.Names,
            filter,
            cancellationToken
        );
    }

    // phase/@when (#386): true or a failed evaluation (which is reported, and fails the run) keeps the phase; only a false result drops it.
    private static bool PhaseIsActive(
        QueryExpression when,
        IQueryRun run,
        SlotBinder binder,
        XPathNode document,
        EvaluationProblems problems
    )
    {
        var focus = new QueryFocus(document, 1, 1);
        if (binder.EnsureBound(when.ReferencedSlots) != QueryStatus.Ok)
        {
            return false;
        }

        if (run.TryEvaluateBoolean(when, in focus, out var value) != QueryStatus.Ok)
        {
            var problem = run.GetProblem();
            problems.Add(in problem);
            return false;
        }

        return value;
    }

    // phase/@from (#385): the selected nodes scope the active patterns; an empty selection is silent, a failed evaluation is reported and fails the run.
    private static bool TrySelectScope(
        QueryExpression from,
        IQueryRun run,
        SlotBinder binder,
        XPathNode document,
        EvaluationProblems problems,
        PatternEvaluator evaluator
    )
    {
        var focus = new QueryFocus(document, 1, 1);
        if (binder.EnsureBound(from.ReferencedSlots) != QueryStatus.Ok)
        {
            return false;
        }

        var sink = new PhaseScopeSink();
        if (run.TryEvaluate(from, in focus, sink) != QueryStatus.Ok)
        {
            var problem = run.GetProblem();
            problems.Add(in problem);
            return false;
        }

        evaluator.Scope = sink.Nodes;
        return true;
    }

    private static void Begin(CompiledProgram program, IssueMapper events, string? systemId)
    {
        var schema = program.Schema;
        var info = new SchematronRunInfo(
            program.Title.AsSpan(),
            program.EffectivePhase.AsSpan(),
            (schema.SchemaVersion ?? string.Empty).AsSpan(),
            schema.Edition,
            schema.Namespaces,
            (systemId ?? string.Empty).AsSpan()
        );
        events.Begin(in info);
    }

    private static void Fail(
        ValidationIssueCollector collector,
        IssueMapper events,
        ValidationIssue failure,
        string? systemId
    )
    {
        collector.Add(failure);
        var code = failure.Code.ToString();
        var error = new SchematronErrorEvent(
            (systemId ?? string.Empty).AsSpan(),
            "/".AsSpan(),
            code.AsSpan(),
            failure.Message.AsSpan(),
            failure
        );
        events.ErrorOccurred(in error);
        events.Finish(new SchematronRunSummary(false, default));
    }

    private static SchematronRunSummary NoActivePattern(IssueMapper events, string? systemId)
    {
        var code = SchematronDiagnosticCodes.NoActivePattern.ToString();
        var error = new SchematronErrorEvent(
            (systemId ?? string.Empty).AsSpan(),
            "/".AsSpan(),
            code.AsSpan(),
            "The run evaluated no pattern: the phase activates none.".AsSpan(),
            null
        );
        events.ErrorOccurred(in error);
        return new SchematronRunSummary(false, default);
    }
}
