namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// A <see langword="for"/> clause (XQuery 1.0, section 3.8.1): <c>for $v as T at $p in E, ...</c>; each binding has the optional type of the items and the optional positional variable.
/// Under XQuery 3.0 (section 3.12.2) a binding may also say <c>allowing empty</c>, which keeps the tuple when the source is empty.
/// </summary>
internal sealed class ForClause : FlworCoreClause
{
    // XQST0089: a for variable and its positional variable do not have distinct names.
    private const string DistinctNamesCode = "XQST0089";

    /// <summary>Initializes a new instance of the <see cref="ForClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="bindings">The bindings in source order, at least one.</param>
    /// <param name="allowingEmpty">For each binding whether it says <c>allowing empty</c>; <see langword="null"/> when none does.</param>
    public ForClause(
        SourceSpan location,
        IReadOnlyList<VariableBinding> bindings,
        IReadOnlyList<bool>? allowingEmpty = null
    )
        : base(location)
    {
        Bindings = bindings;
        _allowingEmpty = allowingEmpty;
    }

    // Parallel to the bindings; XPath's VariableBinding is shared with the XPath grammars, so the flag lives with the clause.
    private readonly IReadOnlyList<bool>? _allowingEmpty;

    /// <summary>Gets a value indicating whether the binding at the index says <c>allowing empty</c>.</summary>
    /// <param name="index">The index of the binding.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public bool IsAllowingEmpty(int index) => _allowingEmpty is { } flags && flags[index];

    /// <summary>Gets the bindings in source order.</summary>
    public IReadOnlyList<VariableBinding> Bindings { get; }

    /// <inheritdoc />
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables
    {
        get
        {
            var names = new List<QualifiedName>(Bindings.Count * 2);
            foreach (var binding in Bindings)
            {
                names.Add(binding.Name);
                if (binding.Position is { } position)
                {
                    names.Add(position);
                }
            }

            return names;
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [.. Bindings];

    /// <inheritdoc />
    public override void Flatten(List<FlworCoreClause> into)
    {
        if (Bindings.Count == 1)
        {
            into.Add(this);
            return;
        }

        for (var i = 0; i < Bindings.Count; i++)
        {
            var binding = Bindings[i];
            into.Add(new ForClause(binding.Location, [binding], [IsAllowingEmpty(i)]));
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        var binding = Bindings[0];

        // The source sees the variables of the earlier clauses only, so it is lowered before the variables of this one are declared.
        var source = context.Lower(binding.Source);
        var itemType = binding.Type is null ? null : SequenceTypeMatcher.Create(binding.Type, context.StaticContext);
        var scope = context.DeclareVariable(binding.Name);
        try
        {
            var name = context.ResolveVariable(binding.Name);
            LoweringContext.VariableScope? positionScope = null;
            try
            {
                XPathQName? position = null;
                if (binding.Position is { } positionName)
                {
                    positionScope = context.DeclareVariable(positionName);
                    position = context.ResolveVariable(positionName);
                    if (position.Value.Equals(name))
                    {
                        throw XQueryErrors.CreateException(
                            DistinctNamesCode,
                            "A for variable and its positional variable must have distinct names.",
                            binding.Location.Offset,
                            binding.Location.Length
                        );
                    }
                }

                return new ForStage(
                    name,
                    position,
                    itemType,
                    source,
                    lowerRest(),
                    binding.Location,
                    IsAllowingEmpty(0)
                );
            }
            finally
            {
                positionScope?.Dispose();
            }
        }
        finally
        {
            scope.Dispose();
        }
    }
}
