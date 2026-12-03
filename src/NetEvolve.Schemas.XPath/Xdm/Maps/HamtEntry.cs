namespace NetEvolve.Schemas.XPath.Xdm.Maps;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One entry of a <see cref="HamtMap"/>: the key, the value, the seeded hash of the key, and the position in the insertion order.</summary>
internal readonly struct HamtEntry
{
    /// <summary>The key.</summary>
    public readonly XdmItem Key;

    /// <summary>The value.</summary>
    public readonly XdmSequence Value;

    /// <summary>The seeded hash of the key; it serves the lookup only and never the order.</summary>
    public readonly int Hash;

    /// <summary>The position in the insertion order of the map: it grows with each entry that is added, and a replaced entry keeps it.</summary>
    public readonly int Sequence;

    /// <summary>Initializes a new instance of the <see cref="HamtEntry"/> struct.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="hash">The seeded hash of the key.</param>
    /// <param name="sequence">The position in the insertion order.</param>
    public HamtEntry(XdmItem key, XdmSequence value, int hash, int sequence)
    {
        Key = key;
        Value = value;
        Hash = hash;
        Sequence = sequence;
    }
}
