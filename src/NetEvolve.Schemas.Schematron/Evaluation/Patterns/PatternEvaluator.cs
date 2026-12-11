namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using NetEvolve.Schemas.Schematron.Evaluation.Annotations;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Evaluation.Dispatch;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The core control flow of validation (design #150 EP-1 to EP-3 and EP-16): every active pattern makes one pass over the instance
/// in document order; per node the first matching rule of a pattern fires, every matching rule of a group fires. A fired rule
/// evaluates its assertions through the <see cref="AssertionEvaluator"/>. The run ends at the first error that the issue limit
/// drops, and the cancellation token is looked at at the start of every pass and every 256th visited node.
/// </summary>
/// <remarks>
/// <para>
/// Not thread-safe: one evaluator per run. It delivers <c>ActivePattern</c> and <c>FiredRule</c> events and leaves <c>Begin</c> and
/// <c>Finish</c> to the composition, which also builds the instance tree: the returned summary is what <c>Finish</c> reports.
/// </para>
/// <para>
/// The events carry the resolved <c>role</c> and <c>flag</c> of the element itself, a dynamic value is read at delivery (see <see cref="AnnotationEvaluator"/>).
/// A rule with <c>visit-each</c> fires once per node its expression selects (maintainer decision of #387): the expression is evaluated
/// with the matched context node as the item, the lets and assertions run with the visited node as the context item, and only the
/// context node counts as matched for the rules after it.
/// The <c>documents</c> attribute (#388) replaces the walk over the instance by one walk per listed document. Every rule whose node kinds can match is asked, in rule order; bucketing
/// the rules by node name is the <see cref="DispatchIndex"/>: with two or more patterns one traversal collects the candidate nodes of all
/// of them (SCH-72), and every pattern then visits only its candidates in document order, so the fired rules and their order are those of a pass
/// over the whole instance. A pattern whose rule contexts have no name test is a candidate of every node of its kinds. A variable that only a rule
/// reads which no node can match is never bound, so its failure is not reported in that case. The run-wide evaluation budget (design #150
/// EP-16, P-X5) charges one unit per visited node and per rule firing and ends the run with <c>NES3503</c> when it is spent; the issue limit and the token end a run as well. The XPath evaluations of the run charge the same budget through the work budget of the XPath evaluation context (#641), so the nodes an axis step visits, the function calls, and the iterations count too. A context that reads a variable is bound
/// before it is matched only when the compiled pattern reports the slot (<see cref="CompiledPattern.ReferencedSlots"/>).
/// </para>
/// </remarks>
internal sealed class PatternEvaluator
{
    // A context that fails on every node reports this many errors per rule and code and pass, and counts the rest.
    private const int MaxReportedContextErrors = 10;

    // The code of a read of a variable that is not bound.
    private const string UnboundVariable = "XPDY0002";

    // The token is checked when the count of visited nodes is a multiple of this power of two.
    private const int CancellationMask = 255;

    private readonly IPatternMatcher _matcher;
    private readonly IQueryRun _run;
    private readonly SlotBinder _binder;
    private readonly AssertionEvaluator _assertions;
    private readonly IEvaluationEvents _events;
    private readonly EvaluationProblems _problems;
    private readonly EvaluationBudget? _budget;
    private readonly CancellationToken _cancellationToken;
    private readonly ContextErrorCounter _contextErrors = new();
    private readonly RuleContextSize _ruleSize;
    private readonly VisitSink _visitSink = new();
    private readonly ISubordinateDocuments? _documents;

    // The state of the documents attribute (#388); created on the first pattern that has one, so the default path allocates nothing.
    private DocumentReferenceSink? _references;
    private HashSet<string>? _seen;
    private List<string>? _subordinate;

    // The system identifier of the subordinate document under evaluation, empty for the instance.
    private string _document = string.Empty;
    private int _visited;
    private int _traversals;

    /// <summary>Initializes a new instance of the <see cref="PatternEvaluator"/> class.</summary>
    /// <param name="matcher">Matches the rule contexts.</param>
    /// <param name="run">The run that evaluates the expressions; the matcher reads its problems from it.</param>
    /// <param name="binder">Binds the variables; the evaluator announces every pattern pass and every firing to it.</param>
    /// <param name="assertions">Evaluates the assertions of a fired rule.</param>
    /// <param name="events">Delivers the events and reports whether the issue limit dropped an error.</param>
    /// <param name="problems">Receives the problems of the evaluation; the same sink as the other parts of the run use.</param>
    /// <param name="budget">The run-wide evaluation budget charged per visited node and per firing, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">Ends the run with an <see cref="System.OperationCanceledException"/>.</param>
    /// <param name="documents">Loads the subordinate documents of the <c>documents</c> attribute, or <see langword="null"/> to refuse them all (#388).</param>
    internal PatternEvaluator(
        IPatternMatcher matcher,
        IQueryRun run,
        SlotBinder binder,
        AssertionEvaluator assertions,
        IEvaluationEvents events,
        EvaluationProblems problems,
        EvaluationBudget? budget,
        CancellationToken cancellationToken,
        ISubordinateDocuments? documents = null
    )
    {
        ArgumentNullException.ThrowIfNull(matcher);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);
        ArgumentNullException.ThrowIfNull(assertions);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(problems);

        _matcher = matcher;
        _ruleSize = new RuleContextSize(matcher, run);
        _run = run;
        _binder = binder;
        _assertions = assertions;
        _events = events;
        _problems = problems;
        _budget = budget;
        _cancellationToken = cancellationToken;
        _documents = documents;
    }

    /// <summary>Gets the number of walks over the whole instance: one per pattern for a single pattern, otherwise one for all patterns.</summary>
    internal int Traversals => _traversals;

    /// <summary>
    /// Gets or sets the nodes selected by <c>phase/@from</c>: when set, a node is visited only if it is one of them or a descendant of one (#385).
    /// An empty set fires nothing.
    /// </summary>
    internal HashSet<XmlNode>? Scope { get; set; }

    private bool IssueLimitReached => _events.HasDroppedError || _problems.HasDroppedError;

    private bool BudgetExhausted => _budget is { IsExhausted: true };

    // The run ends at the first dropped error or when the evaluation budget is spent.
    private bool StopRequested => IssueLimitReached || BudgetExhausted;

    /// <summary>Evaluates every pattern in order, each in one pass over the instance.</summary>
    /// <param name="sets">The active patterns and groups in document order.</param>
    /// <param name="document">The document node of the instance.</param>
    /// <param name="table">The rule index of <paramref name="sets"/>, or <see langword="null"/> to build it for this call; a caller that evaluates the same patterns repeatedly passes the same table.</param>
    /// <returns>The summary for <c>Finish</c>: truncated with <see cref="SchematronDiagnosticCodes.IssueLimitStop"/> when the issue limit ended the run.</returns>
    /// <exception cref="System.OperationCanceledException">The token was canceled; no event is delivered after that.</exception>
    internal SchematronRunSummary Evaluate(
        IReadOnlyList<CompiledRuleSet> sets,
        in XPathNode document,
        DispatchTable? table = null
    )
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(document.Tree);

        _cancellationToken.ThrowIfCancellationRequested();
        if (sets.Count < 2 && table is null)
        {
            return Run(sets, document.Node, null);
        }

        using var index = DispatchIndex.Build(table ?? new DispatchTable(sets), document.Node, _cancellationToken);
        _traversals++;
        return Run(sets, document.Node, index);
    }

    private SchematronRunSummary Run(IReadOnlyList<CompiledRuleSet> sets, XmlNode root, DispatchIndex? index)
    {
        var suppressed = 0;
        for (var i = 0; i < sets.Count; i++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (BudgetExhausted)
            {
                return StopForBudget(suppressed);
            }

            var set = sets[i];
            _binder.BeginPattern(set.Scope);
            _assertions.Annotations.BeginPattern(set.Annotations);
            var role = _assertions.Annotations.ResolvePatternRole(set.Id.Length > 0 ? set.Id : set.Name);
            var documents = set.Documents;
            var failed = false;
            SchematronProblem failure = default;
            if (set.DocumentsQuery is { } query)
            {
                // The references are known before the event, which names them; their problems follow it.
                failed = !TryResolveDocuments(query, root, set, out failure);
                documents = string.Join(" ", _subordinate!);
            }

            var pattern = new SchematronPatternEvent(
                set.Id.AsSpan(),
                documents.AsSpan(),
                set.Name.AsSpan(),
                role.AsSpan(),
                set.IsGroup
            );
            _events.ActivePattern(in pattern);
            _contextErrors.Clear();

            var stopped =
                IssueLimitReached
                || (
                    set.DocumentsQuery is not null ? PassDocuments(set, failed, in failure)
                    : index is null ? Pass(set, root)
                    : Pass(set, i, index)
                );

            suppressed += ReportSuppressedContextErrors(set);
            if (BudgetExhausted)
            {
                return StopForBudget(suppressed);
            }

            if (stopped || IssueLimitReached)
            {
                return new SchematronRunSummary(true, SchematronDiagnosticCodes.IssueLimitStop, suppressed);
            }
        }

        return new SchematronRunSummary(false, default, suppressed);
    }

    // Evaluates the documents expression with the instance document node and collects the distinct absolute references, in order, into
    // _subordinate. A reference resolves against the base URI of the node that yielded it, an atomic value against the instance.
    private bool TryResolveDocuments(
        QueryExpression query,
        XmlNode root,
        CompiledRuleSet set,
        out SchematronProblem failure
    )
    {
        var references = _references ??= new DocumentReferenceSink();
        var uris = _subordinate ??= [];
        var seen = _seen ??= new HashSet<string>(StringComparer.Ordinal);
        references.References.Clear();
        uris.Clear();
        seen.Clear();
        failure = default;

        var focus = new QueryFocus(new XPathNode(root), 1, 1);
        if (
            _binder.EnsureBound(query.ReferencedSlots) != QueryStatus.Ok
            || _run.TryEvaluate(query, in focus, references) != QueryStatus.Ok
        )
        {
            failure = LocatedProblem(set.Scope.Pattern.Location);
            return false;
        }

        var instanceBase = root.BaseUriString;
        foreach (var (reference, baseUri) in references.References)
        {
            var uri = DocumentReferenceSink.Resolve(reference, baseUri ?? instanceBase);
            if (seen.Add(uri))
            {
                uris.Add(uri);
            }
        }

        return true;
    }

    // The pass of a pattern with a documents attribute: its rules run over every listed document and not over the instance.
    // The scope of phase/@from selects nodes of the instance and does not reach into the documents. A document that cannot be loaded
    // is reported and the next one runs.
    private bool PassDocuments(CompiledRuleSet set, bool failed, in SchematronProblem failure)
    {
        if (failed)
        {
            _problems.Add(in failure);
            return StopRequested;
        }

        Debug.Assert(_documents is not null, "A schema with a documents attribute is run with a document loader.");

        var scope = Scope;
        Scope = null;
        try
        {
            var uris = _subordinate!;
            for (var i = 0; i < uris.Count; i++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var uri = uris[i];
                if (!_documents!.TryLoad(uri, out var documentRoot, out var problem))
                {
                    var located = problem.Location.Line == 0 ? problem.At(set.Scope.Pattern.Location) : problem;
                    _problems.Add(in located);
                    if (StopRequested)
                    {
                        return true;
                    }

                    continue;
                }

                _document = uri;
                if (Pass(set, documentRoot))
                {
                    return true;
                }
            }

            return StopRequested;
        }
        finally
        {
            _document = string.Empty;
            Scope = scope;
        }
    }

    // Reports the breach once as an error issue; the run ends with a truncated summary.
    private SchematronRunSummary StopForBudget(int suppressed)
    {
        var problem = new SchematronProblem(
            SchematronDiagnosticCodes.EvaluationLimitStop,
            string.Concat(
                "The evaluation budget of ",
                _budget!.Limit.ToString(CultureInfo.InvariantCulture),
                " units is exhausted; the run ended before all patterns were evaluated."
            ),
            default
        );
        _problems.Add(in problem);
        return new SchematronRunSummary(true, SchematronDiagnosticCodes.EvaluationLimitStop, suppressed);
    }

    // One pass: the document node, then per element the element, its attributes, and its children. Iterative, so the depth
    // of the instance is not limited by the stack.
    private bool Pass(CompiledRuleSet set, XmlNode root)
    {
        _traversals++;
        for (var node = root; !node.IsEmpty; node = Next(node))
        {
            if (Visit(set, node))
            {
                return true;
            }
        }

        return false;
    }

    // The candidates of one pattern from the shared traversal, in document order.
    private bool Pass(CompiledRuleSet set, int position, DispatchIndex index)
    {
        for (var slice = index.SliceStart(position); slice < index.SliceEnd(position); slice++)
        {
            if (Visit(set, index.NodeAt(index.EntryAt(slice)), index.RulesAt(slice)))
            {
                return true;
            }
        }

        return false;
    }

    internal static XmlNode Next(XmlNode node)
    {
        var kind = node.Kind;
        if (kind == XmlNodeKind.Attribute)
        {
            var attribute = node.NextAttribute;
            if (!attribute.IsEmpty)
            {
                return attribute;
            }

            // The attributes of the element are done: continue with its children, else with what follows the element.
            node = node.Parent;
            var first = node.FirstChild;
            if (!first.IsEmpty)
            {
                return first;
            }
        }
        else
        {
            if (kind == XmlNodeKind.Element)
            {
                var attribute = node.FirstAttribute;
                if (!attribute.IsEmpty)
                {
                    return attribute;
                }
            }

            var child = node.FirstChild;
            if (!child.IsEmpty)
            {
                return child;
            }
        }

        while (!node.IsEmpty)
        {
            var sibling = node.NextSibling;
            if (!sibling.IsEmpty)
            {
                return sibling;
            }

            node = node.Parent;
        }

        return default;
    }

    // The node or one of its ancestors is selected; an attribute is a descendant of its element.
    private static bool InScope(HashSet<XmlNode> scope, XmlNode node)
    {
        for (; !node.IsEmpty; node = node.Parent)
        {
            if (scope.Contains(node))
            {
                return true;
            }
        }

        return false;
    }

    // Returns true when the run must end.
    // bucket lists the rules of the pattern that can match the node (kind and name already checked); null visits every rule.
    private bool Visit(CompiledRuleSet set, XmlNode node, int[]? bucket = null)
    {
        if ((++_visited & CancellationMask) == 0)
        {
            _cancellationToken.ThrowIfCancellationRequested();
        }

        if (Scope is { } scope && !InScope(scope, node))
        {
            return StopRequested;
        }

        // One unit per visited node.
        if (_budget is not null && !_budget.Charge(1))
        {
            return true;
        }

        var kind = KindOf(node.Kind);
        var candidate = new XPathNode(node);
        var rules = set.Rules;
        var named = node.Kind is XmlNodeKind.Element or XmlNodeKind.Attribute;
        var nameKnown = false;
        XPathQName name = default;
        var count = bucket?.Length ?? rules.Length;
        for (var n = 0; n < count; n++)
        {
            var i = bucket is null ? n : bucket[n];
            var rule = rules[i];
            if (bucket is null && (rule.Context.NodeKinds & kind) == QueryNodeKinds.None)
            {
                continue;
            }

            // A context whose last steps list their names cannot match a node of another name: skip the XPath match.
            var names = rule.Context.CandidateNames;
            if (bucket is null && named && names.Length > 0)
            {
                if (!nameKnown)
                {
                    name = NameOf(node);
                    nameKnown = true;
                }

                var listed = false;
                foreach (var candidateName in names)
                {
                    if (candidateName.Equals(name))
                    {
                        listed = true;
                        break;
                    }
                }

                if (!listed)
                {
                    continue;
                }
            }

            // A variable is an error only where it is read: the context runs even when a slot failed.
            // The problem of the slot is reported when the context read it (XPDY0002) or when a later expression reads it.
            // Another failure of the context (not XPDY0002) is reported in addition to the problem of a failed slot that the context names.
            // A failed match is reported here, with the flooding cap.
            var deferred = _binder.EnsureBoundDeferred(rule.Context.ReferencedSlots) != QueryStatus.Ok;
            var status = _matcher.Matches(rule.Context, _run, in candidate, out var matched);
            if (status != QueryStatus.Ok)
            {
                if (deferred)
                {
                    _binder.FlushDeferred(rule.Context.ReferencedSlots);
                }

                if (!deferred || _run.GetProblem().Constraint != UnboundVariable)
                {
                    ReportContextError(i, rule.Scope.Rule.Location);
                }
            }

            if (status != QueryStatus.Ok)
            {
                // In a pattern no later rule may fire in place of the rule whose verdict is unknown; in a group they are independent.
                if (set.IsGroup)
                {
                    continue;
                }

                return StopRequested;
            }

            if (!matched)
            {
                continue;
            }

            if ((rule.VisitEach is null ? Fire(rule, in candidate) : FireVisited(rule, in candidate)) || !set.IsGroup)
            {
                return StopRequested;
            }
        }

        return StopRequested;
    }

    // visit-each: the expression is evaluated with the context node as the item; the rule then fires once per selected node, in
    // the order of the selection, with that node as the context item. Only the context node counts as matched (the caller).
    private bool FireVisited(CompiledRule rule, in XPathNode context)
    {
        var expression = rule.VisitEach!;
        _ruleSize.Begin(rule.Context, in context);
        var focus = QueryFocus.ForItem(XdmItem.FromNode(context), 1, -1, _ruleSize);
        _visitSink.Nodes.Clear();
        if (
            _binder.EnsureBound(expression.ReferencedSlots) != QueryStatus.Ok
            || _run.TryEvaluate(expression, in focus, _visitSink) != QueryStatus.Ok
        )
        {
            _problems.Add(LocatedProblem(rule.Scope.Rule.Location));
            return StopRequested;
        }

        var nodes = _visitSink.Nodes;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (Fire(rule, nodes[i], i + 1, nodes.Count))
            {
                return true;
            }
        }

        return StopRequested;
    }

    // Resolves the dynamic role and flags of the rule, delivers the event, then evaluates the assertions in document order.
    private bool Fire(CompiledRule rule, in XPathNode node, int position = 1, int size = -1)
    {
        // One unit per rule firing.
        if (_budget is not null && !_budget.Charge(1))
        {
            return true;
        }

        // last() is the number of siblings the rule context matches; it is counted only when last() is evaluated.
        // A visited node has no such siblings: its position and size are those of the visit-each selection.
        _ruleSize.Begin(rule.Context, in node);
        var focus = QueryFocus.ForItem(XdmItem.FromNode(node), position, size, size < 0 ? _ruleSize : null);
        _binder.BeginFiring(rule.Scope, in focus);
        _assertions.Annotations.BeginRule(rule.Annotations);
        var (role, flags) = _assertions.Annotations.ResolveRuleEvent(
            rule.Id.Length > 0 ? rule.Id : rule.ContextText,
            in focus
        );
        var ruleEvent = new SchematronRuleEvent(
            rule.Id.AsSpan(),
            rule.ContextText.AsSpan(),
            role.AsSpan(),
            flags.AsSpan(),
            _document.AsSpan()
        );
        _events.FiredRule(in ruleEvent);

        var assertions = rule.Assertions;
        for (var i = 0; i < assertions.Length && !StopRequested; i++)
        {
            _ = _assertions.Evaluate(assertions[i], in focus);
        }

        return StopRequested;
    }

    private static XPathQName NameOf(XmlNode node)
    {
        var symbols = node.Name;
        var table = node.Tree!.Names;

        return new XPathQName(Text(table, symbols.NamespaceUri), Text(table, symbols.Local));
    }

    private static string Text(XmlNameTable table, XmlSymbol symbol) =>
        table.TryGetString(symbol, out var text) && text is not null ? text : string.Empty;

    // A predicate of the context has no location of its own; the problem is at the rule that holds it.
    private SchematronProblem LocatedProblem(DocumentLocation ruleLocation)
    {
        var problem = _run.GetProblem();
        return problem.Location.Line == 0 ? problem.At(ruleLocation) : problem;
    }

    private void ReportContextError(int ruleIndex, DocumentLocation ruleLocation)
    {
        var problem = LocatedProblem(ruleLocation);
        if (_contextErrors.Increment(ruleIndex, problem.Constraint) <= MaxReportedContextErrors)
        {
            _problems.Add(in problem);
        }
    }

    // One issue per rule and code names how many errors of the pass were only counted; returns the total of the pass.
    private int ReportSuppressedContextErrors(CompiledRuleSet set)
    {
        var suppressed = 0;
        for (var i = 0; i < _contextErrors.Count; i++)
        {
            var total = _contextErrors.At(i, out var rule, out var code);
            if (total > MaxReportedContextErrors)
            {
                suppressed += total - MaxReportedContextErrors;
                var problem = new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    string.Concat(
                        (total - MaxReportedContextErrors).ToString(CultureInfo.InvariantCulture),
                        " further evaluation errors in the context of the rule '",
                        set.Rules[rule].ContextText,
                        "' were counted and not reported."
                    ),
                    set.Rules[rule].Scope.Rule.Location,
                    code
                );
                _problems.Add(in problem);
            }
        }

        return suppressed;
    }

    internal static QueryNodeKinds KindOf(XmlNodeKind kind)
    {
        Debug.Assert(kind != XmlNodeKind.Namespace, "A namespace node is never visited.");

        return kind switch
        {
            XmlNodeKind.Document => QueryNodeKinds.Document,
            XmlNodeKind.Element => QueryNodeKinds.Element,
            XmlNodeKind.Attribute => QueryNodeKinds.Attribute,
            XmlNodeKind.Text => QueryNodeKinds.Text,
            XmlNodeKind.Comment => QueryNodeKinds.Comment,
            XmlNodeKind.ProcessingInstruction => QueryNodeKinds.ProcessingInstruction,
            _ => QueryNodeKinds.None,
        };
    }

    /// <summary>
    /// Counts the context errors of one pattern pass per rule and error code, so that a context that fails on every node reports its
    /// first errors and is then only counted (design #150 EP-2, error flooding). Allocates only when an error occurs.
    /// </summary>
    private sealed class ContextErrorCounter
    {
        private readonly List<Entry> _entries = [];

        /// <summary>Gets the number of distinct (rule, code) pairs counted since the last <see cref="Clear"/>.</summary>
        public int Count => _entries.Count;

        /// <summary>Counts one error.</summary>
        /// <param name="rule">The index of the rule in its pattern.</param>
        /// <param name="code">The XPath error code, or <see langword="null"/>.</param>
        /// <returns>The number of errors of this rule and code in the pass, this one included.</returns>
        public int Increment(int rule, string? code)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.Rule == rule && string.Equals(entry.Code, code, StringComparison.Ordinal))
                {
                    _entries[i] = new Entry(rule, code, entry.Total + 1);
                    return entry.Total + 1;
                }
            }

            _entries.Add(new Entry(rule, code, 1));
            return 1;
        }

        /// <summary>Gets one counted pair.</summary>
        /// <param name="index">The index, below <see cref="Count"/>.</param>
        /// <param name="rule">The index of the rule in its pattern.</param>
        /// <param name="code">The XPath error code, or <see langword="null"/>.</param>
        /// <returns>The number of errors counted.</returns>
        public int At(int index, out int rule, out string? code)
        {
            var entry = _entries[index];
            rule = entry.Rule;
            code = entry.Code;
            return entry.Total;
        }

        /// <summary>Forgets every count; called at the start of a pattern pass.</summary>
        public void Clear() => _entries.Clear();

        private readonly struct Entry
        {
            internal Entry(int rule, string? code, int total)
            {
                Rule = rule;
                Code = code;
                Total = total;
            }

            internal int Rule { get; }

            internal string? Code { get; }

            internal int Total { get; }
        }
    }
}
