namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Buffers;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Calls the named templates and applies the matching templates for one run (XSLT 2.0 sections 6 and 10.1, #13, #15). A call checks cancellation and the depth, binds the schema-level
/// slots the template reads, saves the slots of the template, binds the parameters (a supplied value converted to the type of the
/// parameter, a tunnel value of the call chain, or the default), runs the body in the frame of the caller, so with the focus of the
/// caller and into its sink, and restores the slots. The tunnel parameters of the call join those of the caller for the duration of the
/// call, so a template that the body calls sees them too. Not thread-safe: one caller per run.
/// </summary>
/// <remarks>
/// Applying templates to a node chooses the matching template of the highest import precedence, then the highest priority (explicit, or
/// the default priority of the best matching alternative of the pattern), then the last in declaration order; a tie of precedence and
/// priority is the recoverable error XTRE0540, reported once per pair of templates and run through <see cref="Warn"/>. A node that no
/// template matches gets the built-in rule of the default mode: an element or document applies the templates to its children, a text or
/// attribute node copies its string value, and anything else produces nothing. Under <c>xslt4</c> an item that is no node has a built-in
/// rule too: an array applies the templates to its members, and an atomic item is written as text. The built-in rule counts against the
/// same depth limit.
/// The depth counter is shared with the function caller of the run (design #150 EP-16).
/// Limitation: the tunnel parameters pass through a stylesheet function
/// that calls a template, where the specification starts the function with none.
/// </remarks>
internal sealed class XsltTemplateCaller
{
    private readonly IXsltFunctionRun _run;
    private readonly ISlotBinder _binder;
    private readonly XsltCallDepth _depth;

    private Dictionary<string, XdmSequence>? _tunnel;
    private HashSet<long>? _reported;
    private XsltMatchRule? _current;
    private XsltTemplateArgument[] _currentArguments = [];
    private string _mode = XsltModes.Default;

    /// <summary>Initializes a new instance of the <see cref="XsltTemplateCaller"/> class.</summary>
    /// <param name="table">The named templates that won the import precedence.</param>
    /// <param name="run">The run that holds the slot values.</param>
    /// <param name="binder">The binder of the schema-level slots of the run.</param>
    /// <param name="maxDepth">The limit of nested calls, 1 to <see cref="XsltFunctionCaller.MaxDepthCeiling"/>; ignored with <paramref name="depth"/>.</param>
    /// <param name="depth">The counter shared with the other callers of the run, or <see langword="null"/> for an own counter.</param>
    internal XsltTemplateCaller(
        XsltTemplateTable table,
        IXsltFunctionRun run,
        ISlotBinder binder,
        int maxDepth = XsltFunctionCaller.DefaultMaxDepth,
        XsltCallDepth? depth = null
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxDepth, XsltFunctionCaller.MaxDepthCeiling);

        Table = table;
        _run = run;
        _binder = binder;
        _depth = depth ?? new XsltCallDepth(maxDepth);
    }

    /// <summary>Gets the named templates.</summary>
    internal XsltTemplateTable Table { get; }

    /// <summary>Gets or sets the receiver of the warning for a recoverable error; <see langword="null"/> drops it.</summary>
    internal Action<SchematronProblem>? Warn { get; set; }

    /// <summary>
    /// Gets a value indicating whether the binding is <c>xslt4</c>: then every item has a built-in rule, not only a node (XSLT 4.0
    /// draft, "Built-in Template Rules").
    /// </summary>
    internal bool Xslt4 { get; set; }

    /// <summary>Gets the number of nested evaluations that are active now, of the whole run.</summary>
    internal int Depth => _depth.Current;

    /// <summary>Calls a template.</summary>
    /// <param name="template">The template.</param>
    /// <param name="frame">The frame of the caller; the body runs in it.</param>
    /// <param name="sink">The sink that receives the result of the body.</param>
    /// <param name="arguments">The evaluated <c>xsl:with-param</c> values.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when a conversion, the body, or a limit failed; the problem is on the frame or the run.</returns>
    /// <exception cref="OperationCanceledException">The token of the frame is canceled.</exception>
    internal QueryStatus TryCall(
        XsltTemplateComponent template,
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments
    )
    {
        var entries = _depth.Entries;
        var status = TryCallCore(template, frame, sink, arguments);
        if (status == QueryStatus.Problem && _depth.Entries != entries)
        {
            _depth.NoteFailure();
        }

        return status;
    }

    private QueryStatus TryCallCore(
        XsltTemplateComponent template,
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments
    )
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(arguments);

        frame.CancellationToken.ThrowIfCancellationRequested();
        if (_depth.IsExhausted)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The limit of {_depth.Max} nested calls of named templates was reached in a call of '{template.DisplayName}'.",
                    template.Location
                )
            );
        }

        _depth.Enter(template.Location);
        var saved = template.SlotCount == 0 ? null : ArrayPool<SavedSlot>.Shared.Rent(template.SlotCount);
        var inherited = _tunnel;
        var focus = frame.Focus;
        var callerOwner = _depth.Owner;
        _depth.Owner = XsltPackageViews.PackageOf(template.Owner);

        // Under XSLT 3.0 the template starts without the group of its caller: the arguments were evaluated before, in the caller.
        var groups = ClearGroup(out var outerGroup, out var outerKey);
        try
        {
            Save(template, saved);
            if (_binder.EnsureBound(template.ReferencedSlots) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            _tunnel = Join(inherited, arguments);
            if (
                template.ContextItem is { } contextItem
                && !contextItem.TryCheck(frame.Focus, template.DisplayName, out var problem)
            )
            {
                return frame.Fail(problem);
            }

            // use="absent": the parameter defaults and the body run without a context item.
            if (template.ContextItem is { Use: XsltContextItemUse.Absent })
            {
                frame.Focus = default;
            }

            var status = Bind(template, frame, sink, arguments);
            if (status != QueryStatus.Ok)
            {
                return status;
            }

            return template.ResultType is { } type
                ? TryRunTyped(template, type, frame, sink)
                : template.Body.TryExecute(frame, sink);
        }
        finally
        {
            if (groups is not null)
            {
                groups.CurrentGroup = outerGroup;
                groups.CurrentGroupingKey = outerKey;
            }

            frame.Focus = focus;
            _depth.Owner = callerOwner;
            _tunnel = inherited;
            Restore(template, saved);
            _depth.Exit();
        }
    }

    // The as attribute: the body runs into an item sink, the value is converted to the type, and the items go on to the caller.
    private static QueryStatus TryRunTyped(
        XsltTemplateComponent template,
        XsltSequenceType type,
        XsltFrame frame,
        ISequenceSink sink
    )
    {
        if (!ConstructionOutput.TryNewItems(frame, sink, template.Location, out var items))
        {
            return QueryStatus.Problem;
        }

        if (template.Body.TryExecute(frame, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var value = items.Result;
        if (!type.TryConvert(in value, out value, out var diagnostic, frame.Run))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The result of the template '{template.DisplayName}' does not match the declared type '{type.Text}' (XTTE0505): {diagnostic.Message}",
                    template.Location,
                    diagnostic.Code
                )
            );
        }

        foreach (var item in value)
        {
            sink.Item(in item);
        }

        return QueryStatus.Ok;
    }

    // The as attribute of xsl:mode: the rule runs into an item sink, the value is converted to the type, and the items go on to the caller.
    private QueryStatus TryRunInMode(
        XsltFrame frame,
        ISequenceSink sink,
        XsltSequenceType type,
        DocumentLocation location,
        Func<ISequenceSink, QueryStatus> run
    )
    {
        if (!ConstructionOutput.TryNewItems(frame, sink, location, out var items))
        {
            return QueryStatus.Problem;
        }

        if (run(items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var value = items.Result;
        if (!type.TryConvert(in value, out value, out var diagnostic, _run))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The result of a rule of the mode '{_mode}' does not match the type '{type.Text}' that the mode declares: {diagnostic.Message}",
                    location,
                    diagnostic.Code
                )
            );
        }

        foreach (var item in value)
        {
            sink.Item(in item);
        }

        return QueryStatus.Ok;
    }

    // Clears the current group and grouping key of the run when the binding starts a template without them; null when it keeps them.
    private IXsltGroupRun? ClearGroup(out XdmSequence? group, out XdmSequence? key)
    {
        group = null;
        key = null;
        if (_run is not IXsltGroupRun { ClearsGroupInTemplates: true } groups)
        {
            return null;
        }

        group = groups.CurrentGroup;
        key = groups.CurrentGroupingKey;
        groups.CurrentGroup = null;
        groups.CurrentGroupingKey = null;
        return groups;
    }

    /// <summary>Applies the templates to the nodes of a sequence; the focus of the frame is each node in turn and is restored afterwards.</summary>
    /// <param name="frame">The frame of the caller.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="items">The selected items.</param>
    /// <param name="order">The order of the items after sorting, or <see langword="null"/> for the order of the sequence.</param>
    /// <param name="arguments">The evaluated <c>xsl:with-param</c> values; the built-in rule passes them on to the children.</param>
    /// <param name="location">The location of the <c>xsl:apply-templates</c> element.</param>
    /// <param name="mode">The key of the mode, or <see cref="XsltModes.Current"/> for the mode of the running rule.</param>
    /// <param name="separator">The text node that follows the result of every item but the last, or <see langword="null"/> for none.</param>
    /// <param name="preceding">The number of nodes that precede the first item among those that templates are applied to, for <c>position()</c>.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when an item is no node, or a match or a body failed.</returns>
    /// <exception cref="OperationCanceledException">The token of the frame is canceled.</exception>
    internal QueryStatus TryApply(
        XsltFrame frame,
        ISequenceSink sink,
        ItemBuffer items,
        int[]? order,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        string mode = XsltModes.Default,
        string? separator = null,
        int preceding = 0
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(mode);

        var outer = frame.Focus;
        var outerMode = _mode;
        if (!string.Equals(mode, XsltModes.Current, StringComparison.Ordinal))
        {
            _mode = mode;
        }

        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(order is null ? i : order[i]);
                if (i > 0 && separator is not null)
                {
                    sink.Text(separator.AsSpan());
                }

                frame.Focus = QueryFocus.ForItem(in item, preceding + i + 1, -1, items);
                var status = TryApplyTo(frame, sink, in item, arguments, location);
                if (status == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return QueryStatus.Ok;
        }
        finally
        {
            frame.Focus = outer;
            _mode = outerMode;
        }
    }

    // A node falls back to the built-in rule when no rule matches, and so does every other item under xslt4. Before XSLT 4.0 another item
    // (an atomic value, a map, an array) has no built-in rule here (XTTE0520); a rule matches it by the pattern ".".
    private QueryStatus TryApplyTo(
        XsltFrame frame,
        ISequenceSink sink,
        in XdmItem item,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        if (Choose(frame, in item, int.MinValue, int.MaxValue, null, out var chosen) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (item.TryGetNode(out var node))
        {
            return Run(frame, sink, in node, chosen, arguments, location);
        }

        var none = default(XPathNode);
        return chosen is null && !item.IsJNode && !Xslt4
            ? frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The select of xsl:apply-templates gave an item that is not a node (XTTE0520).",
                    location,
                    "XTTE0520"
                )
            )
            : Run(frame, sink, in none, chosen, arguments, location);
    }

    // Runs the chosen rule, or the built-in one, as the current template rule.
    private QueryStatus Run(
        XsltFrame frame,
        ISequenceSink sink,
        in XPathNode node,
        XsltMatchRule? chosen,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        XsltExecutable? rest = null
    )
    {
        var outer = _current;
        var outerArguments = _currentArguments;
        _current = chosen;
        _currentArguments = arguments;
        try
        {
            if (Table.ModeOf(_mode, _depth.Owner).ResultType is { } modeType)
            {
                // The as attribute of xsl:mode (XSLT 4.0 draft): the result of every rule, built-in ones included, is converted.
                var focus = node;
                return TryRunInMode(frame, sink, modeType, location, items =>
                    chosen is { } typedRule
                        ? TryCall(typedRule.Template, frame, items, arguments)
                        : TryBuiltIn(frame, items, in focus, arguments, location, rest)
                );
            }

            return chosen is { } rule
                ? TryCall(rule.Template, frame, sink, arguments)
                : TryBuiltIn(frame, sink, in node, arguments, location, rest);
        }
        finally
        {
            _current = outer;
            _currentArguments = outerArguments;
        }
    }

    /// <summary>
    /// Applies the rules of the modules that the module of the current template rule imports to the context node (XSLT 2.0 section 6.6):
    /// the best match among them, else the built-in rule.
    /// </summary>
    /// <param name="frame">The frame of the caller; its context item is the node.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="arguments">The evaluated <c>xsl:with-param</c> values.</param>
    /// <param name="location">The location of the <c>xsl:apply-imports</c> element.</param>
    /// <param name="passOn"><see langword="true"/> to pass the non-tunnel parameters of the current rule on (XSLT 4.0 draft); an explicit value wins.</param>
    /// <returns><see cref="QueryStatus.Problem"/> without a current template rule (XTDE0560), or when a match or a body failed.</returns>
    internal QueryStatus TryApplyImports(
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        bool passOn = false
    ) => TryContinue(frame, sink, arguments, location, nextMatch: false, passOn);

    /// <summary>
    /// Applies the next template rule that matches the context node after the current template rule (XSLT 2.0 section 6.7): the best
    /// match among the rules that rank below it by import precedence, priority, and declaration order, else the built-in rule.
    /// </summary>
    /// <param name="frame">The frame of the caller; its context item is the node.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="arguments">The evaluated <c>xsl:with-param</c> values.</param>
    /// <param name="location">The location of the <c>xsl:next-match</c> element.</param>
    /// <param name="passOn"><see langword="true"/> to pass the non-tunnel parameters of the current rule on (XSLT 4.0 draft); an explicit value wins.</param>
    /// <returns><see cref="QueryStatus.Problem"/> without a current template rule (XTDE0560), or when a match or a body failed.</returns>
    internal QueryStatus TryNextMatch(
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        bool passOn = false
    ) => TryContinue(frame, sink, arguments, location, nextMatch: true, passOn);

    private QueryStatus TryContinue(
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        bool nextMatch,
        bool passOn
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(arguments);

        var name = nextMatch ? "xsl:next-match" : "xsl:apply-imports";
        if (_current is not { } current)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The {name} instruction was evaluated without a current template rule (XTDE0560).",
                    location,
                    "XTDE0560"
                )
            );
        }

        var item = frame.Focus.Item;
        if (
            !item.TryGetNode(out var node)
            && !(item.Kind != XdmItemKind.None && PatternMatcher.HasItemForms(current.Template.Match!))
        )
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The context item of {name} is not a node (XTTE0510).",
                    location,
                    "XTTE0510"
                )
            );
        }

        var status = nextMatch
            ? Choose(frame, in item, int.MinValue, current.Precedence, current, out var chosen)
            : Choose(frame, in item, current.FirstImported, current.Precedence - 1, null, out chosen);
        if (status == QueryStatus.Problem)
        {
            return status;
        }

        if (chosen is null && !item.IsGNode && !Xslt4)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"No template rule follows for the item of {name}, which is not a node (XTTE0510).",
                    location,
                    "XTTE0510"
                )
            );
        }

        return Run(frame, sink, in node, chosen, passOn ? PassOn(arguments) : arguments, location);
    }

    // The non-tunnel arguments of the invocation of the current rule follow the explicit ones, which win (XSLT 4.0 draft, qtspecs issue 1861).
    private XsltTemplateArgument[] PassOn(XsltTemplateArgument[] explicitArguments)
    {
        List<XsltTemplateArgument>? merged = null;
        foreach (var inherited in _currentArguments)
        {
            if (inherited.Tunnel || Array.Exists(explicitArguments, a => !a.Tunnel && a.Key == inherited.Key))
            {
                continue;
            }

            merged ??= [.. explicitArguments];
            merged.Add(inherited);
        }

        return merged is null ? explicitArguments : [.. merged];
    }

    // Finds the template for a node; the patterns are matched in declaration order, so a tie goes to the later template.
    // With <paramref name="after"/>, only the rules that rank below it in the order of precedence, priority, and declaration take part.
    private QueryStatus Choose(
        XsltFrame frame,
        in XdmItem item,
        int lowest,
        int highest,
        XsltMatchRule? after,
        out XsltMatchRule? chosen
    )
    {
        chosen = null;
        var afterPriority = 0m;
        if (after is { } current && TryMatch(frame, in item, current, out _, out afterPriority) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var imported = Table.PackageOfMode(_depth.Owner, _mode);
        XsltMatchRule best = default;
        var bestPriority = 0m;
        XsltMatchRule? tied = null;
        foreach (var rule in Table.Rules)
        {
            if (rule.Precedence < lowest || rule.Precedence > highest)
            {
                continue;
            }

            // The templates of a package are applied by the components of the package only, and the stylesheet applies its own (XSLT 3.0, 3.5);
            // the templates of a public mode that the owner accepted from a package join the mode of the owner (#2344).
            var rulePackage = XsltPackageViews.PackageOf(rule.Template.Owner);
            if (
                !rule.Template.AppliesTo(_mode)
                || !(
                    string.Equals(rulePackage, _depth.Owner, StringComparison.Ordinal)
                    || string.Equals(rulePackage, imported, StringComparison.Ordinal)
                )
            )
            {
                continue;
            }

            if (TryMatch(frame, in item, rule, out var matched, out var priority) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            var beaten =
                chosen is not null
                && (
                    rule.Precedence < best.Precedence || (rule.Precedence == best.Precedence && priority < bestPriority)
                );
            if (!matched || beaten || (after is { } limit && !Ranks(rule, priority, limit, afterPriority)))
            {
                continue;
            }

            tied = chosen is not null && rule.Precedence == best.Precedence && priority == bestPriority ? best : null;
            chosen = rule;
            best = rule;
            bestPriority = priority;
        }

        if (tied is { } earlier)
        {
            return ReportConflict(frame, earlier, best);
        }

        return QueryStatus.Ok;
    }

    // Whether the rule is ordered after the limit rule: lower precedence, else lower priority, else earlier in declaration order.
    private static bool Ranks(XsltMatchRule rule, decimal priority, XsltMatchRule limit, decimal limitPriority) =>
        rule.Precedence != limit.Precedence ? rule.Precedence < limit.Precedence
        : priority != limitPriority ? priority < limitPriority
        : rule.Ordinal < limit.Ordinal;

    // Matches the pattern of a rule against the node; the priority is the explicit one, else the default of the best matching alternative.
    private QueryStatus TryMatch(
        XsltFrame frame,
        in XdmItem item,
        XsltMatchRule rule,
        out bool matched,
        out decimal priority
    )
    {
        var pattern = rule.Template.Match!;
        matched = false;
        priority = 0m;
        if (_binder.EnsureBound(pattern.ReferencedSlots) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (
            PatternMatcher.MatchesItemWithPriority(pattern, frame.Run, in item, out matched, out var found)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        priority = rule.Template.Priority ?? found;
        return QueryStatus.Ok;
    }

    // on-multiple-match="fail" makes the tie the dynamic error XTDE0540; otherwise it is the recoverable error XTRE0540.
    private QueryStatus ReportConflict(XsltFrame frame, XsltMatchRule earlier, XsltMatchRule last)
    {
        var mode = Table.ModeOf(_mode, _depth.Owner);
        var fail = mode.FailOnMultiple;
        var code = fail ? "XTDE0540" : "XTRE0540";
        var problem = new SchematronProblem(
            SchematronDiagnosticCodes.EvaluationFailed,
            $"The templates '{earlier.Template.DisplayName}' (line {earlier.Template.Location.Line}) and '{last.Template.DisplayName}' (line {last.Template.Location.Line}) both match a node with the same import precedence and priority{(fail ? string.Empty : "; the last one in declaration order is chosen")} ({code}).",
            last.Template.Location,
            code
        );
        if (fail)
        {
            return frame.Fail(problem);
        }

        _reported ??= [];
        if (
            mode.WarnOnMultiple
            && Warn is { } warn
            && _reported.Add(((long)earlier.Ordinal << 32) | (uint)last.Ordinal)
        )
        {
            warn(problem);
        }

        return QueryStatus.Ok;
    }

    // For an element that is streamed, the node has its start tag only, and rest applies the templates to the children that are read.
    private QueryStatus TryBuiltIn(
        XsltFrame frame,
        ISequenceSink sink,
        in XPathNode node,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        XsltExecutable? rest = null
    )
    {
        var mode = Table.ModeOf(_mode, _depth.Owner);
        if (mode.WarnOnNoMatch && Warn is { } warn)
        {
            warn(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"No template matches a node in the mode '{_mode}'; the built-in rule applies.",
                    location
                )
            );
        }

        var item = frame.Focus.Item;
        if (item.TryGetJNode(out var jnode))
        {
            return TryBuiltInForJNode(frame, sink, jnode, mode, arguments, location);
        }

        // A map, an array, or an atomic item that is not wrapped in a JNode reaches this point under xslt4 only.
        if (!item.IsNode)
        {
            return TryBuiltInForItem(frame, sink, in item, mode, arguments, location);
        }

        var container = node.Kind is XdmNodeKind.Document or XdmNodeKind.Element;
        switch (mode.OnNoMatch)
        {
            case XsltOnNoMatch.Fail:
                return NoMatch(frame, location);
            case XsltOnNoMatch.DeepSkip:
                return QueryStatus.Ok;
            case XsltOnNoMatch.ShallowSkip:
                if (!container)
                {
                    return QueryStatus.Ok;
                }

                var skipped = TryApplyToContent(frame, sink, in node, arguments, location, attributes: true);
                return skipped == QueryStatus.Ok && rest is not null ? rest.TryExecute(frame, sink) : skipped;
            case XsltOnNoMatch.DeepCopy:
                return PushCopy(frame, sink, in node, location, mode.CopyNamespaces);
            case XsltOnNoMatch.ShallowCopy:
                return container
                    ? new XsltCopyExecutable(
                        new XsltBodyExecutable(
                            rest is null
                                ? [new XsltBuiltInContentExecutable(this, arguments, location)]
                                : [new XsltBuiltInContentExecutable(this, arguments, location), rest]
                        ),
                        location,
                        0,
                        copyNamespaces: mode.CopyNamespaces
                    ).TryExecute(frame, sink)
                    : PushCopy(frame, sink, in node, location, mode.CopyNamespaces);
            default:
                switch (node.Kind)
                {
                    case XdmNodeKind.Document:
                    case XdmNodeKind.Element:
                        return rest is null
                            ? TryApplyToContent(frame, sink, in node, arguments, location, attributes: false)
                            : rest.TryExecute(frame, sink);
                    case XdmNodeKind.Text:
                    case XdmNodeKind.Attribute:
                        sink.Text(node.Node.StringValue.AsSpan());
                        return QueryStatus.Ok;
                    default:
                        return QueryStatus.Ok;
                }
        }
    }

    private QueryStatus NoMatch(XsltFrame frame, DocumentLocation location) =>
        frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                $"No template matches a node in the mode '{_mode}', and its on-no-match is fail (XTDE0555).",
                location,
                "XTDE0555"
            )
        );

    // The built-in rules for a JNode (XSLT 4.0 draft, "Built-in Template Rules"); the focus of the frame is the JNode.
    private QueryStatus TryBuiltInForJNode(
        XsltFrame frame,
        ISequenceSink sink,
        XPathJNode jnode,
        XsltModeComponent mode,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        switch (mode.OnNoMatch)
        {
            case XsltOnNoMatch.Fail:
                return NoMatch(frame, location);
            case XsltOnNoMatch.DeepSkip:
                return jnode.IsRoot ? TryApplyToContent(frame, sink, jnode, arguments, location) : QueryStatus.Ok;
            case XsltOnNoMatch.DeepCopy:
                sink.Item(frame.Focus.Item);
                return ConstructionOutput.Surface(frame, sink, location);
            case XsltOnNoMatch.ShallowCopy:
                return new XsltCopyExecutable(
                    new XsltBodyExecutable([new XsltBuiltInContentExecutable(this, arguments, location)]),
                    location,
                    0
                ).TryExecute(frame, sink);
            default:
                return TryApplyToContent(frame, sink, jnode, arguments, location);
        }
    }

    // The built-in rules for an item that is no node (XSLT 4.0 draft, "Built-in Template Rules"). xsl:copy returns such an item
    // unchanged, so shallow-copy and deep-copy do the same.
    private QueryStatus TryBuiltInForItem(
        XsltFrame frame,
        ISequenceSink sink,
        in XdmItem item,
        XsltModeComponent mode,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        switch (mode.OnNoMatch)
        {
            case XsltOnNoMatch.Fail:
                return NoMatch(frame, location);
            case XsltOnNoMatch.DeepSkip:
                return QueryStatus.Ok;
            case XsltOnNoMatch.DeepCopy:
            case XsltOnNoMatch.ShallowCopy:
                sink.Item(in item);
                return ConstructionOutput.Surface(frame, sink, location);
            default:
                if (XdmArray.TryGet(in item, out var array))
                {
                    return TryApplyToMembers(frame, sink, array!, arguments, location);
                }

                // Text-only copy writes the text of an atomic item; a map or another function gives nothing.
                if (mode.OnNoMatch == XsltOnNoMatch.TextOnlyCopy && AtomicText.TryGet(in item, out var text))
                {
                    sink.Text(text.AsSpan());
                }

                return QueryStatus.Ok;
        }
    }

    // As select="?*": the items of all members, one after the other.
    private QueryStatus TryApplyToMembers(
        XsltFrame frame,
        ISequenceSink sink,
        XdmArray array,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        using var members = new ItemBuffer(frame.MaxSequenceLength);
        for (var i = 0; i < array.Size && !members.Overflow; i++)
        {
            foreach (var member in array[i])
            {
                members.Item(in member);
            }
        }

        return TryApplyToChildren(frame, sink, members, arguments, location);
    }

    /// <summary>Applies the templates of the current mode to the children of a JNode; the built-in rules do this.</summary>
    /// <param name="frame">The frame of the caller.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="jnode">The JNode.</param>
    /// <param name="arguments">The values that the built-in rule passes on.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns>The status.</returns>
    internal QueryStatus TryApplyToContent(
        XsltFrame frame,
        ISequenceSink sink,
        XPathJNode jnode,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        using var children = new ItemBuffer(frame.MaxSequenceLength);
        foreach (var child in jnode.Children())
        {
            children.Item(XdmItem.FromJNode(child));
            if (children.Overflow)
            {
                break;
            }
        }

        return TryApplyToChildren(frame, sink, children, arguments, location);
    }

    /// <summary>
    /// Applies the templates of a streamable mode to the children of a streamed document (#2509). A node that a rule matches is read
    /// with its subtree and the rule runs over it; the built-in rules run while the document is read.
    /// </summary>
    internal QueryStatus TryApplyStreamed(
        XsltFrame frame,
        ISequenceSink sink,
        StreamedDocumentReader document,
        DocumentLocation location,
        string mode
    )
    {
        var outer = frame.Focus;
        var outerMode = _mode;
        _mode = mode;
        try
        {
            return document.TryDispatch(new StreamedRules(this, frame, location), sink);
        }
        finally
        {
            frame.Focus = outer;
            _mode = outerMode;
        }
    }

    private sealed class StreamedRules(XsltTemplateCaller caller, XsltFrame frame, DocumentLocation location)
        : IXsltStreamedRules
    {
        public QueryStatus TryChoose(in XPathNode node, out XsltMatchRule? rule, out bool subtree)
        {
            var item = XdmItem.FromNode(node);
            var status = caller.Choose(frame, in item, int.MinValue, int.MaxValue, null, out rule);
            subtree = rule is not null || Mode.OnNoMatch == XsltOnNoMatch.DeepCopy;
            return status;
        }

        public QueryStatus TryRun(
            in XPathNode node,
            int position,
            XsltMatchRule? rule,
            ISequenceSink sink,
            Func<int, ISequenceSink, QueryStatus>? children
        )
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            frame.Focus = new QueryFocus(node, position, position);
            var rest = children is null ? null : new StreamedContent(caller, node, Mode, children, location);
            return caller.Run(frame, sink, in node, rule, [], location, rest);
        }

        private XsltModeComponent Mode => caller.Table.ModeOf(caller._mode, caller._depth.Owner);
    }

    // The children of a streamed element: their positions follow those of the attributes that the built-in rule applied to.
    private sealed class StreamedContent(
        XsltTemplateCaller caller,
        XPathNode element,
        XsltModeComponent mode,
        Func<int, ISequenceSink, QueryStatus> children,
        DocumentLocation location
    ) : XsltExecutable
    {
        internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
        {
            if (caller._depth.IsExhausted)
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationLimitStop,
                        $"The limit of {caller._depth.Max} nested applications of templates was reached.",
                        location
                    )
                );
            }

            var preceding = 0;
            if (mode.OnNoMatch is XsltOnNoMatch.ShallowCopy or XsltOnNoMatch.ShallowSkip)
            {
                for (var a = element.Node.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
                {
                    preceding++;
                }
            }

            caller._depth.Enter(location);
            try
            {
                return children(preceding, sink);
            }
            finally
            {
                caller._depth.Exit();
            }
        }
    }

    private static QueryStatus PushCopy(
        XsltFrame frame,
        ISequenceSink sink,
        in XPathNode node,
        DocumentLocation location,
        bool copyNamespaces = true
    )
    {
        var item = XdmItem.FromNode(node);
        return ConstructionOutput.PushCopy(frame, sink, in item, in location, copyNamespaces);
    }

    /// <summary>Applies the templates of the current mode to the children of a node, and to its attributes first when asked; the built-in rules do this.</summary>
    /// <param name="frame">The frame of the caller.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <param name="node">The node.</param>
    /// <param name="arguments">The values that the built-in rule passes on.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="attributes"><see langword="true"/> to include the attributes of an element.</param>
    /// <returns>The status.</returns>
    internal QueryStatus TryApplyToContent(
        XsltFrame frame,
        ISequenceSink sink,
        in XPathNode node,
        XsltTemplateArgument[] arguments,
        DocumentLocation location,
        bool attributes
    )
    {
        using var children = new ItemBuffer(frame.MaxSequenceLength);
        for (
            var attribute = attributes ? node.Node.FirstAttribute : default;
            !attribute.IsEmpty;
            attribute = attribute.NextAttribute
        )
        {
            children.Item(XdmItem.FromNode(new XPathNode(attribute)));
        }

        for (var child = node.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            children.Item(XdmItem.FromNode(new XPathNode(child)));
        }

        return TryApplyToChildren(frame, sink, children, arguments, location);
    }

    private QueryStatus TryApplyToChildren(
        XsltFrame frame,
        ISequenceSink sink,
        ItemBuffer children,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        if (_depth.IsExhausted)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The limit of {_depth.Max} nested applications of templates was reached.",
                    location
                )
            );
        }

        if (children.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The children of a node have more than the limit of {frame.MaxSequenceLength} items.",
                    location
                )
            );
        }

        _depth.Enter(location);
        try
        {
            return TryApply(frame, sink, children, null, arguments, location, XsltModes.Current);
        }
        finally
        {
            _depth.Exit();
        }
    }

    // The tunnel parameters of the call replace those of the same name that the caller passed on.
    private static Dictionary<string, XdmSequence>? Join(
        Dictionary<string, XdmSequence>? inherited,
        XsltTemplateArgument[] arguments
    )
    {
        var joined = inherited;
        foreach (var argument in arguments)
        {
            if (!argument.Tunnel)
            {
                continue;
            }

            if (ReferenceEquals(joined, inherited))
            {
                joined = inherited is null
                    ? []
                    : new Dictionary<string, XdmSequence>(inherited, StringComparer.Ordinal);
            }

            joined![argument.Key] = argument.Value;
        }

        return joined;
    }

    private QueryStatus Bind(
        XsltTemplateComponent template,
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments
    )
    {
        foreach (var parameter in template.Parameters)
        {
            if (!TryFind(parameter, arguments, out var value))
            {
                if (parameter.Default is not { } fallback)
                {
                    return frame.Fail(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.EvaluationFailed,
                            $"The required {(parameter.Tunnel ? "tunnel " : string.Empty)}parameter '{parameter.Name}' of the template '{template.DisplayName}' was not supplied (XTDE0700).",
                            parameter.Location,
                            "XTDE0700"
                        )
                    );
                }

                if (fallback.TryEvaluate(frame, sink, out value) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }
            else if (parameter.Type is { } type && !type.TryConvert(in value, out value, out var diagnostic, _run))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"The argument '{parameter.Name}' of the template '{template.DisplayName}' does not match the required type '{type.Text}' (XTTE0590): {diagnostic.Message}",
                        parameter.Location,
                        diagnostic.Code
                    )
                );
            }

            _run.SetValue(parameter.Slot, in value);
        }

        return QueryStatus.Ok;
    }

    private bool TryFind(XsltTemplateParameter parameter, XsltTemplateArgument[] arguments, out XdmSequence value)
    {
        if (parameter.Tunnel)
        {
            value = XdmSequence.Empty;
            return _tunnel is not null && _tunnel.TryGetValue(parameter.Key, out value);
        }

        foreach (var argument in arguments)
        {
            if (!argument.Tunnel && string.Equals(argument.Key, parameter.Key, StringComparison.Ordinal))
            {
                value = argument.Value;
                return true;
            }
        }

        value = XdmSequence.Empty;
        return false;
    }

    private void Save(XsltTemplateComponent template, SavedSlot[]? saved)
    {
        for (var i = 0; saved is not null && i < template.SlotCount; i++)
        {
            saved[i] = _run.TryGetValue(template.SlotBase + i, out var value) ? new SavedSlot(true, value) : default;
        }
    }

    private void Restore(XsltTemplateComponent template, SavedSlot[]? saved)
    {
        if (saved is null)
        {
            return;
        }

        for (var i = 0; i < template.SlotCount; i++)
        {
            if (saved[i].Bound)
            {
                var value = saved[i].Value;
                _run.SetValue(template.SlotBase + i, in value);
            }
            else
            {
                _run.ClearValue(template.SlotBase + i);
            }
        }

        // Cleared, because a pooled array must not keep the values of a call alive.
        ArrayPool<SavedSlot>.Shared.Return(saved, clearArray: true);
    }

    private readonly struct SavedSlot
    {
        internal SavedSlot(bool bound, XdmSequence value)
        {
            Bound = bound;
            Value = value;
        }

        internal bool Bound { get; }

        internal XdmSequence Value { get; }
    }
}
