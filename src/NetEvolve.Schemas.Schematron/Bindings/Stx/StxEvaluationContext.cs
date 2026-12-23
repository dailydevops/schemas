namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;

/// <summary>What the streaming evaluator may see of the current node: its position, its string value, and the attributes of the current element.</summary>
internal sealed class StxEvaluationContext
{
    internal StxEvaluationContext(int position, string value, IReadOnlyDictionary<string, string> attributes)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(attributes);
        Position = position;
        Value = value;
        Attributes = attributes;
    }

    /// <summary>Gets the position of the node among the siblings processed so far (1-based).</summary>
    internal int Position { get; }

    /// <summary>Gets the string value of the context item; the caller supplies what it has buffered.</summary>
    internal string Value { get; }

    /// <summary>Gets the attributes of the context element by <see cref="StxAttributeKey"/>: the local name, qualified by the namespace name when there is one.</summary>
    internal IReadOnlyDictionary<string, string> Attributes { get; }
}
