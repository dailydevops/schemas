namespace NetEvolve.Schemas.XPath.Context;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Gives the value of a host slot that holds none, so that a host can compute a variable when it is first read.</summary>
internal interface IHostSlotResolver
{
    /// <summary>Tries to give the value of a slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="value">The value when the resolver owns the slot.</param>
    /// <returns><see langword="true"/> when the resolver owns the slot.</returns>
    bool TryResolve(int slot, out XdmSequence value);
}
