namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The XPath 4.0 form of a <see langword="for"/> binding that takes the members of an array (<c>for member</c>) or the keys and values of the
/// entries of a map (<c>for key</c> and <c>for value</c>) instead of the items of a sequence.
/// </summary>
/// <param name="Kind">The kind of the binding.</param>
/// <param name="ValueName">The expanded name of the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</param>
/// <param name="ValueType">The type the value must match, or <see langword="null"/>.</param>
/// <param name="ValuePosition">The expanded name of the position variable of the value variable, or <see langword="null"/>.</param>
internal sealed record StructuredBinding(
    ForBindingKind Kind,
    XPathQName? ValueName,
    SequenceTypeMatcher? ValueType,
    XPathQName? ValuePosition
);
