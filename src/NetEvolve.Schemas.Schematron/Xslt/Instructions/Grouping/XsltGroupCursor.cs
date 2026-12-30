namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// What a grouping by adjacent keys or by pattern remembers about the items before the current one: the key of the previous item, or
/// whether it matched. The same cursor serves a population that is known as a whole and one that is read burst by burst.
/// </summary>
internal sealed class XsltGroupCursor(int keyCapacity) : IDisposable
{
    private ItemBuffer? _keys;

    /// <summary>Gets or sets the text of the key of the previous item, or <see langword="null"/> before the first item.</summary>
    internal string? PreviousKey { get; set; }

    /// <summary>Gets or sets a value indicating whether the previous item matched the pattern.</summary>
    internal bool PreviousMatched { get; set; }

    /// <summary>Gets or sets the number of items seen.</summary>
    internal int Count { get; set; }

    /// <summary>Gets the buffer that receives the key values of one item.</summary>
    internal ItemBuffer Keys => _keys ??= new ItemBuffer(keyCapacity);

    /// <inheritdoc />
    public void Dispose() => _keys?.Dispose();
}
