namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The XPath 4.0 form of a <see langword="for"/> binding that takes the members of an array (<c>for member</c>) or the keys and values of the
/// entries of a map (<c>for key</c> and <c>for value</c>) instead of the items of a sequence.
/// </summary>
internal sealed class StructuredBinding
{
    /// <summary>Initializes a new instance of the <see cref="StructuredBinding"/> class.</summary>
    /// <param name="kind">The kind of the binding.</param>
    /// <param name="valueName">The expanded name of the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</param>
    /// <param name="valueType">The type the value must match, or <see langword="null"/>.</param>
    /// <param name="valuePosition">The expanded name of the position variable of the value variable, or <see langword="null"/>.</param>
    /// <param name="coercion">The coercion plan of the declared type of the member, key, or value variable, or <see langword="null"/> when it only has to match.</param>
    /// <param name="valueCoercion">The coercion plan of the declared type of the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</param>
    public StructuredBinding(
        ForBindingKind kind,
        XPathQName? valueName,
        SequenceTypeMatcher? valueType,
        XPathQName? valuePosition,
        CoercionPlan? coercion = null,
        CoercionPlan? valueCoercion = null
    )
    {
        Kind = kind;
        ValueName = valueName;
        ValueType = valueType;
        ValuePosition = valuePosition;
        Coercion = coercion;
        ValueCoercion = valueCoercion;
    }

    /// <summary>Gets the kind of the binding.</summary>
    public ForBindingKind Kind { get; }

    /// <summary>Gets the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</summary>
    public XPathQName? ValueName { get; }

    /// <summary>Gets the type the value must match, or <see langword="null"/>.</summary>
    public SequenceTypeMatcher? ValueType { get; }

    /// <summary>Gets the position variable of the value variable, or <see langword="null"/>.</summary>
    public XPathQName? ValuePosition { get; }

    /// <summary>Gets the coercion plan of the declared type of the member, key, or value variable (XPath 4.0), or <see langword="null"/>.</summary>
    public CoercionPlan? Coercion { get; }

    /// <summary>Gets the coercion plan of the declared type of the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</summary>
    public CoercionPlan? ValueCoercion { get; }
}
