namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// A <c>group by</c> clause (XQuery 3.0, section 3.10.7): <c>group by $k := expr, ...</c>. It groups the tuples of the stream before it by the keys of its grouping variables,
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
    /// <remarks>A spec with an expression is a binding clause before the clause (XQuery 3.0, section 3.10.7), so the clause that remains names variables only.</remarks>
    public override void Flatten(List<FlworCoreClause> into)
    {
        var plain = new List<GroupingSpec>(Specs.Count);
        foreach (var spec in Specs)
        {
            if (!spec.BindsKey)
            {
                plain.Add(spec);
                continue;
            }

            into.Add(new GroupKeyClause(spec));
            plain.Add(
                new GroupingSpec(
                    spec.Location,
                    spec.Name,
                    null,
                    new VariableReference(spec.Name.Location, spec.Name),
                    false,
                    spec.Collation
                )
            );
        }

        into.Add(new GroupByClause(Location, plain));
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

        var specs = new GroupByStage.Spec[Specs.Count];
        var grouping = new XPathQName[specs.Length];
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = Specs[i];
            try
            {
                grouping[i] = context.ResolveVariable(spec.Name);
            }
            catch (XPathException failure) when (failure.Diagnostic.QName.Equals(XPathErrorCodes.XPST0008))
            {
                throw NotInScope(spec);
            }

            // The variable must be one of the tuple, not merely in scope.
            var key = tuple.Contains(grouping[i]) ? context.Lower(spec.Key) : throw NotInScope(spec);
            specs[i] = new GroupByStage.Spec(key, FlworCollations.Resolve(context, spec.Collation, spec.Location));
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

        // The grouping variables are those of the tuple, so the stages after this one see them without a new declaration.
        return new GroupByStage(
            [.. rebound],
            grouping,
            specs,
            lowerRest(),
            Location,
            context.StaticContext.Version >= XPathVersion.V40
        );
    }

    private static XPathException NotInScope(GroupingSpec spec) =>
        XQueryErrors.CreateException(
            NotInScopeCode,
            "A grouping variable without an expression must be a variable that the clauses before the group by clause bind.",
            spec.Location.Offset,
            spec.Location.Length
        );
}
