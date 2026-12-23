namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>A <see langword="let"/> clause (XQuery 1.0, section 3.8.1): <c>let $v as T := E, ...</c>; each binding has the optional type of the whole value.</summary>
internal sealed class LetClause : FlworCoreClause
{
    /// <summary>Initializes a new instance of the <see cref="LetClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="bindings">The bindings in source order, at least one.</param>
    public LetClause(SourceSpan location, IReadOnlyList<VariableBinding> bindings)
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
            var names = new List<QualifiedName>(Bindings.Count);
            foreach (var binding in Bindings)
            {
                names.Add(binding.Name);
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
            into.Add(new LetClause(binding.Location, [binding]));
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        var binding = Bindings[0];
        var source = context.Lower(binding.Source);
        var type = binding.Type is null ? null : SequenceTypeMatcher.Create(binding.Type, context.StaticContext);
        using var scope = context.DeclareVariable(binding.Name);
        var name = context.ResolveVariable(binding.Name);
        return new LetStage(name, type, source, lowerRest(), binding.Location);
    }
}
