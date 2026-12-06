namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System;
using System.Collections.Generic;

/// <summary>Helpers that keep child lists of syntax nodes read-only.</summary>
internal static class NodeList
{
    /// <summary>Takes the array over as the read-only list of a node without copying it.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="owned">The array and its ownership.</param>
    /// <returns>The array as a read-only list.</returns>
    public static IReadOnlyList<T> Own<T>(OwnedList<T> owned) => owned.Items;

    /// <summary>Copies the source into a new read-only list so later changes of the source do not leak into the tree.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The source list.</param>
    /// <returns>A read-only copy.</returns>
    public static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> source)
    {
        if (source.Count == 0)
        {
            return Array.Empty<T>();
        }

        var copy = new T[source.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = source[i];
        }

        return copy;
    }
}
