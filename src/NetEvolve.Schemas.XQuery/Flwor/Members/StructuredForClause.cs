namespace NetEvolve.Schemas.XQuery.Flwor.Members;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// A <c>for member</c>, <c>for key</c>, or <c>for value</c> binding of XQuery 4.0: the variable takes the members of an array, or the keys and
/// the values of the entries of a map. The binding is one clause of the tuple stream; the binding data is a <see cref="VariableBinding"/> of the XPath tree.
/// </summary>
internal sealed class StructuredForClause : FlworCoreClause
{
    // XQST0089: the variables of one binding do not have distinct names.
    private const string DistinctNamesCode = "XQST0089";

    /// <summary>Initializes a new instance of the <see cref="StructuredForClause"/> class.</summary>
    /// <param name="location">The offset and length of the binding in the query text.</param>
    /// <param name="binding">The binding; its <see cref="VariableBinding.Kind"/> is set.</param>
    public StructuredForClause(SourceSpan location, VariableBinding binding)
        : base(location) => Binding = binding;

    /// <summary>Gets the binding.</summary>
    public VariableBinding Binding { get; }

    /// <inheritdoc />
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables
    {
        get
        {
            var names = new List<QualifiedName> { Binding.Name };
            if (Binding.Position is { } position)
            {
                names.Add(position);
            }

            if (Binding.ValueName is { } valueName)
            {
                names.Add(valueName);
            }

            if (Binding.ValuePosition is { } valuePosition)
            {
                names.Add(valuePosition);
            }

            return names;
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [Binding];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        // The source sees the variables of the earlier clauses only, so it is lowered before the variables of this one are declared.
        var source = context.Lower(Binding.Source);
        var itemType = FlowLowerings.LowerBindingType(Binding, context);
        var valueType = Binding.ValueType is null
            ? null
            : SequenceTypeMatcher.Create(Binding.ValueType, context.StaticContext);

        var scopes = new List<IDisposable>(4);
        try
        {
            scopes.Add(context.DeclareVariable(Binding.Name));
            var name = context.ResolveVariable(Binding.Name);
            XPathQName? position = null;
            if (Binding.Position is { } positionName)
            {
                scopes.Add(context.DeclareVariable(positionName));
                position = context.ResolveVariable(positionName);
            }

            XPathQName? valueName = null;
            if (Binding.ValueName is { } declaredValue)
            {
                scopes.Add(context.DeclareVariable(declaredValue));
                valueName = context.ResolveVariable(declaredValue);
            }

            XPathQName? valuePosition = null;
            if (Binding.ValuePosition is { } declaredValuePosition)
            {
                scopes.Add(context.DeclareVariable(declaredValuePosition));
                valuePosition = context.ResolveVariable(declaredValuePosition);
            }

            RequireDistinct(name, position, valueName, valuePosition);

            var structured = new StructuredBinding(
                Binding.Kind!.Value,
                valueName,
                valueType,
                valuePosition,
                FlowLowerings.LowerBindingCoercion(Binding, context),
                FlowLowerings.LowerValueCoercion(Binding, context)
            );
            return new StructuredForStage(name, position, itemType, structured, source, lowerRest(), Binding.Location);
        }
        finally
        {
            for (var i = scopes.Count - 1; i >= 0; i--)
            {
                scopes[i].Dispose();
            }
        }
    }

    private void RequireDistinct(
        XPathQName name,
        XPathQName? position,
        XPathQName? valueName,
        XPathQName? valuePosition
    )
    {
        XPathQName?[] names = [name, position, valueName, valuePosition];
        for (var i = 0; i < names.Length; i++)
        {
            for (var j = i + 1; j < names.Length; j++)
            {
                if (names[i] is { } left && names[j] is { } right && left.Equals(right))
                {
                    throw XQueryErrors.CreateException(
                        DistinctNamesCode,
                        "The variables of a for binding must have distinct names.",
                        Binding.Location.Offset,
                        Binding.Location.Length
                    );
                }
            }
        }
    }
}
