namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>A <see langword="for"/> clause (XQuery 1.0, section 3.8.1): <c>for $v as T at $p in E, ...</c>; each binding has the optional type of the items and the optional positional variable.</summary>
internal sealed class ForClause : FlworCoreClause
{
    // XQST0089: a for variable and its positional variable do not have distinct names.
    private const string DistinctNamesCode = "XQST0089";

    /// <summary>Initializes a new instance of the <see cref="ForClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="bindings">The bindings in source order, at least one.</param>
    public ForClause(SourceSpan location, IReadOnlyList<VariableBinding> bindings)
        : base(location) => Bindings = bindings;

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

        foreach (var binding in Bindings)
        {
            into.Add(new ForClause(binding.Location, [binding]));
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

                return new ForStage(name, position, itemType, source, lowerRest(), binding.Location);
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
