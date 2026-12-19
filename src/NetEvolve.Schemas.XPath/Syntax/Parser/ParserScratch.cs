namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Hands the scratch stack of a parse from one parse of a thread to the next: the stack is a list of sixteen references, which every
/// parse would otherwise allocate and drop again.
/// </summary>
/// <remarks>A parse takes the list for its whole run and gives it back, emptied, when it ends, also when it fails; a parse that finds none creates one.</remarks>
internal static class ParserScratch
{
    private const int InitialCapacity = 16;

    // A list that grew past this for a hostile input is dropped instead of kept alive on the thread.
    private const int MaxKeptCapacity = 256;

    [ThreadStatic]
    private static List<Expression>? s_cached;

    /// <summary>Takes the scratch list of the thread, or creates one.</summary>
    /// <returns>An empty list.</returns>
    internal static List<Expression> Rent()
    {
        var list = s_cached;
        if (list is null)
        {
            return new List<Expression>(InitialCapacity);
        }

        s_cached = null;
        return list;
    }

    /// <summary>Empties a list and keeps it for the next parse of the thread.</summary>
    /// <param name="list">The list from <see cref="Rent"/>.</param>
    internal static void Return(List<Expression> list)
    {
        list.Clear();
        if (list.Capacity <= MaxKeptCapacity)
        {
            s_cached = list;
        }
    }
}
