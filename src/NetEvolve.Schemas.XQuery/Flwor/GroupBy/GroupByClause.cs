namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// A <c>group by</c> clause (XQuery 3.0, section 3.12.4): <c>group by $k := expr, ...</c>. It groups the tuples of the stream before it by the keys of its grouping variables,
/// binds the grouping variables to the keys, and rebinds every other variable of the tuple to the concatenation of its values in the tuples of the group.
/// </summary>
internal sealed class GroupByClause : FlworCoreClause
{
    // XQST0094: a grouping variable without an expression is not a variable of the tuple stream.
    private const string NotInScopeCode = "XQST0094";

    /// <summary>Initializes a new instance of the <see cref="GroupByClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="specs">The grouping specs in source order, at least one.</param>
    public GroupByClause(SourceSpan location, IReadOnlyList<GroupingSpec> specs)
        : base(location) => Specs = specs;

    /// <summary>Gets the grouping specs in source order.</summary>
    public IReadOnlyList<GroupingSpec> Specs { get; }

    /// <inheritdoc />
    /// <remarks>The clause occurs only where the grammar of XQuery 3.0 allows any order, so the rank of the fixed order of XQuery 1.0 never applies to it.</remarks>
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables
    {
        get
        {
            var names = new List<QualifiedName>(Specs.Count);
            foreach (var spec in Specs)
            {
                names.Add(spec.Name);
            }

            return names;
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes
    {
        get
        {
            var keys = new List<SyntaxNode>(Specs.Count);
            foreach (var spec in Specs)
            {
                keys.Add(spec.Key);
            }

            return keys;
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest) =>
        Lower(context, lowerRest, []);

    /// <inheritdoc />
    public override FlworStage Lower(
        LoweringContext context,
        Func<FlworStage> lowerRest,
        IReadOnlyList<FlworCoreClause> preceding
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);
        ArgumentNullException.ThrowIfNull(preceding);

        // The keys see the variables before the clause only, so they are lowered before the grouping variables are declared.
        var keys = new ExecutableNode?[Specs.Count];
        var types = new SequenceTypeMatcher?[keys.Length];
        var collations = new XPathCollation[keys.Length];
        for (var i = 0; i < keys.Length; i++)
        {
            var spec = Specs[i];
            keys[i] = spec.BindsKey ? context.Lower(spec.Key) : null;
            types[i] = spec.Type is null ? null : SequenceTypeMatcher.Create(spec.Type, context.StaticContext);
            collations[i] = FlworCollations.Resolve(context, spec.Collation, spec.Location);
        }

        // The variables of the tuple stream: what the clauses before this one bind, a name bound twice being one variable, the innermost.
        var tuple = new List<XPathQName>();
        foreach (var clause in preceding)
        {
            foreach (var name in clause.BoundVariables)
            {
                var resolved = context.ResolveVariable(name);
                if (!tuple.Contains(resolved))
                {
                    tuple.Add(resolved);
                }
            }
        }

        var scopes = new List<LoweringContext.VariableScope>(keys.Length);
        try
        {
            var grouping = new XPathQName[keys.Length];
            for (var i = 0; i < grouping.Length; i++)
            {
                scopes.Add(context.DeclareVariable(Specs[i].Name));
                grouping[i] = context.ResolveVariable(Specs[i].Name);
            }

            // A name that occurs in several specs is one variable: the last spec with an expression gives the key of every spec of that name, because the clause
            // binds the expressions first and then groups by the variables.
            var sources = new int[keys.Length];
            for (var i = 0; i < sources.Length; i++)
            {
                sources[i] = i;
                for (var j = 0; j < sources.Length; j++)
                {
                    if (Specs[j].BindsKey && grouping[j].Equals(grouping[i]))
                    {
                        sources[i] = j;
                    }
                }

                if (!Specs[i].BindsKey && sources[i] == i)
                {
                    // Without an expression the variable must be one of the tuple, not merely in scope.
                    keys[i] = tuple.Contains(grouping[i]) ? context.Lower(Specs[i].Key) : throw NotInScope(Specs[i]);
                }
            }

            var specs = new GroupByStage.Spec[keys.Length];
            for (var i = 0; i < specs.Length; i++)
            {
                specs[i] = new GroupByStage.Spec(keys[i], types[i], collations[i], sources[i]);
            }

            // A grouping variable replaces the variable of its name, so it is not rebound to the concatenation.
            var rebound = new List<XPathQName>(tuple.Count);
            foreach (var name in tuple)
            {
                if (Array.IndexOf(grouping, name) < 0)
                {
                    rebound.Add(name);
                }
            }

            return new GroupByStage([.. rebound], grouping, specs, lowerRest(), Location);
        }
        finally
        {
            foreach (var scope in scopes)
            {
                scope.Dispose();
            }
        }
    }

    private static XPathException NotInScope(GroupingSpec spec) =>
        XQueryErrors.CreateException(
            NotInScopeCode,
            "A grouping variable without an expression must be a variable that the clauses before the group by clause bind.",
            spec.Location.Offset,
            spec.Location.Length
        );
}
