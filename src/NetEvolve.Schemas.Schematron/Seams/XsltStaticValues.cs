namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// The static parameters and static variables of a stylesheet (XSLT 3.0 section 9.6, #1524) in declaration order. A static value is
/// settled at build time, so a <c>use-when</c> condition reads it; every condition binds the values to a run of its own, in the slots
/// that <see cref="Names"/> gives.
/// </summary>
/// <remarks>
/// The object also carries what every evaluation at build time shares: the token of the build and one <see cref="Budget"/>, so the
/// static values, the <c>use-when</c> conditions, and the shadow attributes of a build are canceled together and charge one budget.
/// One run that has the values bound is kept for the binding that asked for it, so K values and M conditions bind K values once
/// and not K x M times. A build is single-threaded; the object is not.
/// </remarks>
internal sealed class XsltStaticValues
{
    /// <summary>The units of work that the evaluations of one build may spend together, as many as a validation run.</summary>
    internal const long DefaultWorkUnits = 1_000_000_000;

    private readonly List<string> _names = [];
    private readonly List<Entry> _entries = [];
    private readonly CancellationToken _cancellationToken;
    private IQueryBinding? _runBinding;
    private IQueryRun? _run;

    /// <summary>Initializes the values of a build.</summary>
    /// <param name="workUnits">The units of work that all evaluations may spend together.</param>
    /// <param name="cancellationToken">The token of the build, which every evaluation observes.</param>
    internal XsltStaticValues(long workUnits = DefaultWorkUnits, CancellationToken cancellationToken = default)
    {
        _cancellationToken = cancellationToken;
        Budget = new XPathWorkBudget(workUnits);
    }

    /// <summary>Gets the budget that every evaluation of the build charges.</summary>
    internal XPathWorkBudget Budget { get; }

    /// <summary>Gets the names of the values in declaration order; the index is the slot.</summary>
    internal IReadOnlyList<string> Names => _names;

    /// <summary>
    /// Adds a value and evaluates it once, so a problem of the value is reported where it is declared. A value of the builder is a
    /// literal; a default is the compiled <see langword="select"/>.
    /// </summary>
    /// <param name="binding">The binding that compiles and runs the value.</param>
    /// <param name="scope">The scope of the declaration; only the values added so far are visible.</param>
    /// <param name="name">The name as written.</param>
    /// <param name="literal">The literal value of the caller, or <see langword="null"/> to use <paramref name="select"/>.</param>
    /// <param name="select">The select expression; used when there is no literal.</param>
    /// <param name="declared">The canonical <see langword="as"/> type, or <see langword="null"/>.</param>
    /// <param name="location">The location of the declaration.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when the value does not compile or fails.</returns>
    internal bool TryAdd(
        IQueryBinding binding,
        QueryStaticScope scope,
        string name,
        string? literal,
        string select,
        string? declared,
        in DocumentLocation location,
        out SchematronProblem problem
    )
    {
        QueryExpression? expression = null;
        problem = default;
        if (literal is null)
        {
            var valueScope = new QueryStaticScope(
                scope.Namespaces,
                _names.ToArray(),
                scope.BaseUri,
                scope.Edition,
                declared,
                scope.DefaultElementNamespace,
                scope.DefaultCollation
            );
            if (
                !binding.TryCompile(select.AsSpan(), QueryExpressionKind.Value, valueScope, out expression, out problem)
            )
            {
                return false;
            }
        }

        if (!TryAcquire(binding, out var run, out problem))
        {
            return false;
        }

        var entry = new Entry(_names.Count, literal, expression, declared, location);
        if (!TryBind(run, entry, out problem))
        {
            return false;
        }

        _entries.Add(entry);
        _names.Add(name);
        return true;
    }

    /// <summary>
    /// Gets the run of the build for a binding, with every value bound. The run is shared by all evaluations of the build for that binding, owns the
    /// token and the <see cref="Budget"/>, and is not to be disposed by the caller.
    /// </summary>
    /// <param name="binding">The binding that compiled the expressions to evaluate.</param>
    /// <param name="run">The run.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when a value fails or the budget is spent.</returns>
    internal bool TryAcquire(IQueryBinding binding, out IQueryRun run, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(binding);

        problem = default;
        if (_run is not null && ReferenceEquals(_runBinding, binding))
        {
            run = _run;
            return true;
        }

        ReleaseRun();
        var fresh = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), _cancellationToken);
        if (fresh is XPathQueryRun xpath)
        {
            xpath.WorkBudget = Budget;
        }

        if (!TryBind(fresh, out problem))
        {
            fresh.Dispose();
            run = fresh;
            return false;
        }

        _run = fresh;
        _runBinding = binding;
        run = fresh;
        return true;
    }

    /// <summary>
    /// Gets a run for the evaluations of a build: the shared run of the values when there are any, otherwise a run of its own that the
    /// caller disposes.
    /// </summary>
    /// <param name="statics">The values of the build, or <see langword="null"/> for none.</param>
    /// <param name="binding">The binding that compiled the expressions to evaluate.</param>
    /// <param name="run">The run.</param>
    /// <param name="owned"><see langword="true"/> when the caller disposes the run.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when a value fails or the budget is spent.</returns>
    internal static bool TryAcquire(
        XsltStaticValues? statics,
        IQueryBinding binding,
        out IQueryRun run,
        out bool owned,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(binding);

        owned = statics is null;
        if (statics is not null)
        {
            return statics.TryAcquire(binding, out run, out problem);
        }

        problem = default;
        run = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), default);
        return true;
    }

    /// <summary>Disposes the shared run; the next evaluation begins another one.</summary>
    internal void ReleaseRun()
    {
        _run?.Dispose();
        _run = null;
        _runBinding = null;
    }

    /// <summary>Binds every value to a run.</summary>
    /// <param name="run">The run.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when a value fails.</returns>
    internal bool TryBind(IQueryRun run, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(run);

        foreach (var entry in _entries)
        {
            if (!TryBind(run, entry, out problem))
            {
                return false;
            }
        }

        problem = default;
        return true;
    }

    private static bool TryBind(IQueryRun run, Entry entry, out SchematronProblem problem)
    {
        var status = QueryStatus.Ok;
        if (entry.Literal is null)
        {
            status = run.TryBindVariable(entry.Slot, entry.Expression!, default);
        }
        else if (entry.Declared is { } type && run is IParameterRun typed)
        {
            status = typed.TryBindParameter(entry.Slot, entry.Literal, type, entry.Location);
        }
        else
        {
            run.BindVariable(entry.Slot, entry.Literal);
        }

        problem = status == QueryStatus.Ok ? default : run.GetProblem();
        return status == QueryStatus.Ok;
    }

    private sealed class Entry
    {
        internal Entry(
            int slot,
            string? literal,
            QueryExpression? expression,
            string? declared,
            DocumentLocation location
        )
        {
            Slot = slot;
            Literal = literal;
            Expression = expression;
            Declared = declared;
            Location = location;
        }

        internal int Slot { get; }

        internal string? Literal { get; }

        internal QueryExpression? Expression { get; }

        internal string? Declared { get; }

        internal DocumentLocation Location { get; }
    }
}
