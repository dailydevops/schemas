namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.Resources;

/// <summary>
/// The static parameters and static variables of a stylesheet (XSLT 3.0 section 9.6, #1524) in declaration order. A static value is
/// settled at build time, so a <c>use-when</c> condition reads it; every condition binds the values to a run of its own, in the slots
/// that <see cref="Names"/> gives.
/// </summary>
internal sealed class XsltStaticValues
{
    private readonly List<string> _names = [];
    private readonly List<Entry> _entries = [];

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

        _entries.Add(new Entry(_names.Count, literal, expression, declared, location));
        _names.Add(name);
        using var run = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), default);
        if (TryBind(run, out problem))
        {
            return true;
        }

        _names.RemoveAt(_names.Count - 1);
        _entries.RemoveAt(_entries.Count - 1);
        return false;
    }

    /// <summary>Binds every value to a run.</summary>
    /// <param name="run">The run.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when a value fails.</returns>
    internal bool TryBind(IQueryRun run, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(run);

        problem = default;
        foreach (var entry in _entries)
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

            if (status != QueryStatus.Ok)
            {
                problem = run.GetProblem();
                return false;
            }
        }

        return true;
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
