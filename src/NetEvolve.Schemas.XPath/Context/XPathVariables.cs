namespace NetEvolve.Schemas.XPath.Context;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The variables bound for an evaluation. Not thread-safe; one instance per evaluation context.</summary>
public sealed class XPathVariables
{
    private readonly Dictionary<XPathQName, XdmSequence> _values = [];
    private XdmSequence[] _slots = [];
    private bool[] _slotBound = [];

    internal XPathVariables() { }

    /// <summary>Gets or sets the number of calls of an inline function whose late-bound host variable had no value at the call; the host reads it to tell a self-reference that cannot terminate from another unbound variable.</summary>
    internal int LateUnbound { get; set; }

    /// <summary>Binds a variable to one item.</summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The value.</param>
    public void Set(XPathQName name, in XdmItem value) => _values[name] = XdmSequence.Create(value);

    /// <summary>Binds a variable to a sequence.</summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The value.</param>
    public void Set(XPathQName name, XdmSequence value) => _values[name] = value;

    /// <summary>Gets or sets the resolver of the host slots that have no value; a host language that computes variables on first use (XQuery global variables) sets it for the span of one evaluation.</summary>
    internal IHostSlotResolver? SlotResolver { get; set; }

    internal bool TryGetSlot(int slot, out XdmSequence value)
    {
        if ((uint)slot < (uint)_slotBound.Length && _slotBound[slot])
        {
            value = _slots[slot];
            return true;
        }

        if (SlotResolver is { } resolver)
        {
            return resolver.TryResolve(slot, out value);
        }

        value = default;
        return false;
    }

    internal bool IsPendingSlot(int slot) => SlotResolver is { } resolver && resolver.IsPending(slot);

    internal bool TryGet(XPathQName name, out XdmSequence value) => _values.TryGetValue(name, out value);

    /// <summary>Gets the value of a bound variable.</summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The variable is not bound (XPDY0002).</exception>
    internal XdmSequence Get(XPathQName name) =>
        _values.TryGetValue(name, out var value) ? value : throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);

    /// <summary>Unbinds a variable, as the end of the scope of a range variable of a for, some, or every expression does when nothing was bound before.</summary>
    /// <param name="name">The variable name.</param>
    internal void Remove(XPathQName name) => _ = _values.Remove(name);

    internal void Clear() => _values.Clear();

    /// <summary>Attaches the slot arrays of the host. The arrays are read live, so the host stores into them directly; it attaches them again when it replaces them. The name-keyed values are unaffected.</summary>
    /// <param name="values">The values by slot.</param>
    /// <param name="bound">Whether the slot has a value, by slot.</param>
    internal void AttachSlots(XdmSequence[] values, bool[] bound)
    {
        _slots = values;
        _slotBound = bound;
    }

    /// <summary>Gets the value of a host slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The slot has no value (XPDY0002).</exception>
    internal XdmSequence GetSlot(int slot) =>
        (uint)slot < (uint)_slotBound.Length && _slotBound[slot] ? _slots[slot]
        : SlotResolver is { } resolver && resolver.TryResolve(slot, out var resolved) ? resolved
        : throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
}
