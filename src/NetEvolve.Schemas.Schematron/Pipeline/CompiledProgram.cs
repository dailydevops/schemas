namespace NetEvolve.Schemas.Schematron.Pipeline;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Evaluation.Dispatch;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Modules;

/// <summary>
/// The compiled schema of the pipeline: the effective model with the selected phase, the binding that compiled it, the plan of the
/// variables, and the active patterns with their compiled rules. Immutable apart from the dispatch table that the first run with two or more patterns builds; every run of the validator reads it and writes nothing.
/// </summary>
/// <remarks>
/// Every expression is compiled once, at build, by the binding (no run compiles one). What a
/// run changes lives in a context of <see cref="Contexts"/>, whose name table already holds the names of the schema; a test pins
/// concurrent runs.
/// </remarks>
internal sealed class CompiledProgram : CompiledSchema
{
    private DispatchTable? _dispatch;

    internal CompiledProgram(
        SchematronSchema schema,
        string effectivePhase,
        string title,
        IQueryBinding binding,
        IPatternMatcher matcher,
        QueryResources resources,
        ScopePlan plan,
        IReadOnlyList<CompiledRuleSet> sets,
        XsltModuleTables? xsltTables = null,
        bool xsltAssertions = false,
        DynamicFunctionHost? dynamic = null,
        ResultDocumentSettings? resultDocuments = null
    )
        : base(schema, effectivePhase)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(matcher);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(sets);

        Title = title;
        Binding = binding;
        Matcher = matcher;
        Resources = resources;
        Plan = plan;
        Sets = sets;
        XsltTables = xsltTables;
        XsltAssertions = xsltAssertions;
        Dynamic = dynamic;
        ResultDocuments = resultDocuments;
        var recorder = (CompilingBinding)binding;
        SchemaNames = recorder.Names;
        Contexts = new ValidationContextPool(SchemaNames);
    }

    /// <summary>Gets the element names and namespace URIs that the expressions mention; they are interned in every context.</summary>
    internal IReadOnlyList<string> SchemaNames { get; }

    /// <summary>Gets the pool of the per-validation contexts.</summary>
    internal ValidationContextPool Contexts { get; }

    /// <summary>Gets the text of the title of the schema, empty when it has none.</summary>
    internal string Title { get; }

    internal IQueryBinding Binding { get; }

    internal IPatternMatcher Matcher { get; }

    /// <summary>Gets the resolver adapter that every run of the validator hands to the binding.</summary>
    internal QueryResources Resources { get; }

    internal ScopePlan Plan { get; }

    /// <summary>Gets the active patterns and groups in document order; empty when the phase activates none.</summary>
    internal IReadOnlyList<CompiledRuleSet> Sets { get; }

    /// <summary>Gets the rule index of <see cref="Sets"/> for the single-pass dispatch, built at the first run that has two or more patterns and shared by every run.</summary>
    internal DispatchTable Dispatch => _dispatch ??= new DispatchTable(Sets);

    /// <summary>
    /// Gets the tables of the XSLT declarations (functions, globals, keys, and decimal formats) that the schema links, or
    /// <see langword="null"/> when it links none. Limitation: a run reads the globals through the plan and calls the functions, but not the keys.
    /// </summary>
    internal XsltModuleTables? XsltTables { get; }

    /// <summary>Gets a value indicating whether a run evaluates <c>xsl:assert</c> (#27).</summary>
    internal bool XsltAssertions { get; }

    /// <summary>Gets what the EXSLT Dynamic functions need (#68), or <see langword="null"/> when the build has none.</summary>
    internal DynamicFunctionHost? Dynamic { get; }

    /// <summary>Gets the writer, bounds, and output definitions of <c>xsl:result-document</c>, or <see langword="null"/> without a writer (#2717).</summary>
    internal ResultDocumentSettings? ResultDocuments { get; }
}
