namespace NetEvolve.Schemas.Schematron.Bindings.Registry;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// An expression compiled by <see cref="XPathQueryBinding"/>: the compiled XPath expression, the slots it reads with the name each
/// slot has in the scope it was compiled in, and the declared type of the variable it is the value of. Immutable; shared by every run.
/// </summary>
internal sealed class XPathQueryExpression : QueryExpression
{
    private readonly int[] _slots;
    private readonly int[] _deferred;

    internal XPathQueryExpression(
        XPathExpression expression,
        DocumentLocation location,
        int[] slots,
        XPathQName[] names,
        string? declaredType,
        SequenceTypeCheck? typeCheck = null,
        int[]? deferredSlots = null
    )
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(names);

        Expression = expression;
        Location = location;
        _slots = slots;
        _deferred = deferredSlots ?? [];
        Names = names;
        DeclaredType = declaredType;
        TypeCheck = typeCheck;
    }

    internal XPathExpression Expression { get; }

    /// <summary>Gets the location of problems that the run reports for this expression.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>Gets the names of the slots, parallel to <see cref="ReferencedSlots"/>.</summary>
    internal XPathQName[] Names { get; }

    internal string? DeclaredType { get; }

    /// <summary>Gets the bound type when <see cref="DeclaredType"/> is a sequence type beyond the four atomic ones (#392).</summary>
    internal SequenceTypeCheck? TypeCheck { get; }

    internal override ReadOnlySpan<int> ReferencedSlots => _slots;

    internal override bool ReadsSlotOnlyInFunctionBody(int slot) => Array.IndexOf(_deferred, slot) >= 0;

    internal override QueryExpression At(DocumentLocation location) =>
        new XPathQueryExpression(Expression, location, _slots, Names, DeclaredType, TypeCheck, _deferred);
}
