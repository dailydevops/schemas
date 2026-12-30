namespace NetEvolve.Schemas.XQuery.Flwor.Window;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// A window clause (XQuery 3.0, section 3.10.4): <c>for tumbling window $w as T in E start ... when S end ... when N</c> or the sliding form. The window variable takes the
/// items of a window; the start and end conditions bind the current item, its position, and its neighbors. Every variable of the clause must have its own name (XQST0103).
/// </summary>
internal sealed class WindowClause : FlworCoreClause
{
    // XQST0103: two variables of a window clause have the same expanded name.
    private const string DistinctNamesCode = "XQST0103";

    /// <summary>Initializes a new instance of the <see cref="WindowClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="sliding">Whether the windows may overlap.</param>
    /// <param name="name">The window variable.</param>
    /// <param name="type">The declared type of the window, or <see langword="null"/>.</param>
    /// <param name="source">The binding sequence.</param>
    /// <param name="start">The start condition; an absent start clause of XQuery 4.0 is a condition without variables and without <see langword="when"/>.</param>
    /// <param name="end">The end condition, or <see langword="null"/> for a tumbling window without one.</param>
    /// <param name="onlyEnd">Whether the end condition says <c>only end</c>.</param>
    public WindowClause(
        SourceSpan location,
        bool sliding,
        QualifiedName name,
        SequenceType? type,
        Expression source,
        WindowCondition start,
        WindowCondition? end,
        bool onlyEnd
    )
        : base(location)
    {
        Sliding = sliding;
        Name = name;
        Type = type;
        Source = source;
        Start = start;
        End = end;
        OnlyEnd = onlyEnd;
    }

    /// <summary>Gets a value indicating whether the windows may overlap.</summary>
    public bool Sliding { get; }

    /// <summary>Gets the window variable.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared type of the window, or <see langword="null"/>.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the binding sequence.</summary>
    public Expression Source { get; }

    /// <summary>Gets the start condition.</summary>
    public WindowCondition Start { get; }

    /// <summary>Gets the end condition, or <see langword="null"/>.</summary>
    public WindowCondition? End { get; }

    /// <summary>Gets a value indicating whether the end condition says <c>only end</c>.</summary>
    public bool OnlyEnd { get; }

    /// <inheritdoc />
    /// <remarks>The clause occurs only where the grammar of XQuery 3.0 allows any order, so the rank of the fixed order of XQuery 1.0 never applies to it.</remarks>
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables
    {
        get
        {
            var names = new List<QualifiedName> { Name };
            AddNames(Start, names);
            if (End is not null)
            {
                AddNames(End, names);
            }

            return names;
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes
    {
        get
        {
            var nodes = new List<SyntaxNode> { Source };
            if (Start.When is { } startWhen)
            {
                nodes.Add(startWhen);
            }

            if (End?.When is { } endWhen)
            {
                nodes.Add(endWhen);
            }

            return nodes;
        }
    }

    private static void AddNames(WindowCondition condition, List<QualifiedName> names)
    {
        foreach (var name in new[] { condition.Current, condition.Position, condition.Previous, condition.Next })
        {
            if (name is not null)
            {
                names.Add(name);
            }
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        // The binding sequence sees the variables of the earlier clauses only. The start condition sees the variables of the start, the end condition those of both,
        // and the clauses after the window clause see all of them, so the scopes open in that order and close together.
        var source = context.Lower(Source);
        var matcher = Type is null ? null : SequenceTypeMatcher.Create(Type, context.StaticContext);
        var seen = new List<XPathQName>(9);
        var scopes = new List<LoweringContext.VariableScope>(9);
        try
        {
            var start = Declare(context, Start, seen, scopes);
            var startWhen = Start.When is null ? null : context.Lower(Start.When);
            WindowStage.Variables? end = null;
            ExecutableNode? endWhen = null;
            if (End is not null)
            {
                end = Declare(context, End, seen, scopes);
                endWhen = End.When is null ? null : context.Lower(End.When);
            }

            scopes.Add(context.DeclareVariable(Name));
            var name = context.ResolveVariable(Name);
            CheckDistinct(name, Name, seen);
            return new WindowStage(
                Sliding,
                name,
                matcher,
                source,
                start,
                startWhen,
                end,
                endWhen,
                OnlyEnd,
                lowerRest(),
                Location
            );
        }
        finally
        {
            for (var i = scopes.Count - 1; i >= 0; i--)
            {
                scopes[i].Dispose();
            }
        }
    }

    private static WindowStage.Variables Declare(
        LoweringContext context,
        WindowCondition condition,
        List<XPathQName> seen,
        List<LoweringContext.VariableScope> scopes
    ) =>
        new(
            DeclareOne(context, condition.Current, seen, scopes),
            DeclareOne(context, condition.Position, seen, scopes),
            DeclareOne(context, condition.Previous, seen, scopes),
            DeclareOne(context, condition.Next, seen, scopes)
        );

    private static XPathQName? DeclareOne(
        LoweringContext context,
        QualifiedName? name,
        List<XPathQName> seen,
        List<LoweringContext.VariableScope> scopes
    )
    {
        if (name is null)
        {
            return null;
        }

        scopes.Add(context.DeclareVariable(name));
        var resolved = context.ResolveVariable(name);
        CheckDistinct(resolved, name, seen);
        return resolved;
    }

    private static void CheckDistinct(XPathQName resolved, QualifiedName name, List<XPathQName> seen)
    {
        if (seen.Contains(resolved))
        {
            throw XQueryErrors.CreateException(
                DistinctNamesCode,
                "The variables of a window clause must have distinct names.",
                name.Location.Offset,
                name.Location.Length
            );
        }

        seen.Add(resolved);
    }
}
