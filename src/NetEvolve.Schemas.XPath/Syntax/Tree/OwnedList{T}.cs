namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Wraps an array whose ownership passes to a syntax node; the caller must not touch it afterwards.</summary>
/// <typeparam name="T">The element type.</typeparam>
internal readonly struct OwnedList<T>
{
    /// <summary>Initializes a new instance of the <see cref="OwnedList{T}"/> struct.</summary>
    /// <param name="items">The array the node takes over without copying.</param>
    public OwnedList(T[] items) => Items = items;

    /// <summary>Gets the array.</summary>
    public T[] Items { get; }
}
