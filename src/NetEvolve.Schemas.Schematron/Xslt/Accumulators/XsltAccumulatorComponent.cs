namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System;
using System.Collections.Generic;
using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A compiled <c>xsl:accumulator</c> declaration (XSLT 3.0 section 18.2): the expanded name, the initial value, the optional type, and
/// the rules in declaration order. It holds no run state, so one component serves every run. <c>$value</c> lives in
/// <see cref="ValueSlot"/>, the first slot above the schema, as the first parameter of a stylesheet function does, and the rule
/// bodies take the slots up to <see cref="ValueSlot"/> + <see cref="SlotCount"/>.
/// </summary>
internal sealed class XsltAccumulatorComponent
{
    private readonly XsltAccumulatorRule[] _rules;
    private readonly int[] _referencedSlots;

    internal XsltAccumulatorComponent(
        XPathQName name,
        string displayName,
        QueryExpression initial,
        XsltSequenceType? type,
        XsltAccumulatorRule[] rules,
        int valueSlot,
        int slotCount,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(rules);

        Name = name;
        DisplayName = displayName;
        Initial = initial;
        Type = type;
        _rules = rules;
        ValueSlot = valueSlot;
        SlotCount = slotCount;
        Location = location;

        var slots = new SlotSet().Add(initial);
        foreach (var rule in rules)
        {
            _ = slots.Add(rule.Match.ReferencedSlots).Add(rule.Use).Add(rule.Body);
        }

        // The slots of the rules themselves are bound by the evaluation; only the slots of the schema are bound first.
        var schema = new List<int>();
        foreach (var slot in slots.ToArray())
        {
            if (slot < valueSlot)
            {
                schema.Add(slot);
            }
        }

        _referencedSlots = schema.ToArray();
    }

    /// <summary>Gets the expanded name; an unprefixed name has no namespace.</summary>
    internal XPathQName Name { get; set; }

    /// <summary>Gets the name as written, for messages.</summary>
    internal string DisplayName { get; }

    /// <summary>Gets the initial value, evaluated without a focus.</summary>
    internal QueryExpression Initial { get; }

    /// <summary>Gets the declared type of the values, or <see langword="null"/> for any.</summary>
    internal XsltSequenceType? Type { get; }

    /// <summary>Gets the rules in declaration order.</summary>
    internal ReadOnlySpan<XsltAccumulatorRule> Rules => _rules;

    /// <summary>Gets the slot of <c>$value</c>.</summary>
    internal int ValueSlot { get; }

    /// <summary>Gets the number of slots from <see cref="ValueSlot"/> on that the rules use.</summary>
    internal int SlotCount { get; }

    /// <summary>Gets the location of the <c>xsl:accumulator</c> element.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>Gets the slots of the schema that the initial value and the rules read, which a build binds first.</summary>
    internal ReadOnlySpan<int> ReferencedSlots => _referencedSlots;
}
