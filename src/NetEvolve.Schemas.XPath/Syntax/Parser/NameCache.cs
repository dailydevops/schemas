namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Threading;

/// <summary>
/// Shares the strings of the names of expressions: the same few names (<c>Invoice</c>, <c>count</c>, <c>xs</c>) occur in every expression of
/// a rule set, so each parse would otherwise allocate them again.
/// </summary>
/// <remarks>
/// The cache is a fixed table of 512 slots that is read and written without a lock: a slot holds an immutable string, a reference write is
/// atomic, and a lost or overwritten entry only costs one allocation. Only names up to 48 characters are kept, so the table never holds more
/// than about 50 KB whatever the input. Literals are never cached, only names.
/// </remarks>
internal static class NameCache
{
    private const int Slots = 512;
    private const int MaxLength = 48;

    private static readonly string?[] Table = new string?[Slots];

    /// <summary>Returns the string of a name, the cached instance when the table holds it.</summary>
    /// <param name="name">The name.</param>
    /// <returns>A string equal to <paramref name="name"/>.</returns>
    internal static string Intern(ReadOnlySpan<char> name)
    {
        if (name.Length == 0)
        {
            return string.Empty;
        }

        if (name.Length > MaxLength)
        {
            return name.ToString();
        }

        var hash = 2166136261u;
        foreach (var c in name)
        {
            hash = (hash ^ c) * 16777619u;
        }

        var index = (int)(hash & (Slots - 1));
        var cached = Volatile.Read(ref Table[index]);
        if (cached is not null && name.SequenceEqual(cached.AsSpan()))
        {
            return cached;
        }

        var created = name.ToString();
        Volatile.Write(ref Table[index], created);
        return created;
    }
}
