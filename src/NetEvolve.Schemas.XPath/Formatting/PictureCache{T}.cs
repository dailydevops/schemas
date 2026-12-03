namespace NetEvolve.Schemas.XPath.Formatting;

using System;
using System.Collections.Concurrent;

/// <summary>
/// A bounded, thread-safe cache of parsed picture strings, so that a picture that a call site passes again and again is parsed once. Only
/// valid pictures are cached (an invalid one throws on every call anyway), and the cached picture is immutable after parsing.
/// </summary>
/// <typeparam name="T">The parsed picture.</typeparam>
/// <remarks>
/// Limitation: a picture longer than <see cref="MaxKeyLength"/> is never cached, and a full cache is emptied before the next
/// picture is added; the bound keeps a host that builds many different pictures from growing memory without limit.
/// </remarks>
internal sealed class PictureCache<T>
    where T : class
{
    /// <summary>The number of pictures the cache holds before it is emptied.</summary>
    internal const int Capacity = 128;

    /// <summary>The longest picture string that is cached.</summary>
    internal const int MaxKeyLength = 256;

    private readonly ConcurrentDictionary<string, T> _entries = new(StringComparer.Ordinal);

    /// <summary>Gets the number of cached pictures.</summary>
    internal int Count => _entries.Count;

    /// <summary>Gets the parsed picture of a string, parsing it when it is not cached.</summary>
    /// <param name="key">The picture string.</param>
    /// <param name="parse">The parser: the picture string in, the picture and the broken rule out.</param>
    /// <param name="picture">The picture, <see langword="null"/> when the string is not valid.</param>
    /// <param name="problem">The rule that is broken, <see langword="null"/> when the string is valid.</param>
    /// <returns><see langword="true"/> when the string is valid.</returns>
    public bool TryGet(string key, Parser parse, out T? picture, out string? problem)
    {
        if (_entries.TryGetValue(key, out picture))
        {
            problem = null;
            return true;
        }

        if (!parse(key, out picture, out problem))
        {
            return false;
        }

        if (key.Length <= MaxKeyLength)
        {
            if (_entries.Count >= Capacity)
            {
                _entries.Clear();
            }

            // A concurrent parse of the same string made an equal picture; either one is correct.
            picture = _entries.GetOrAdd(key, picture!);
        }

        return true;
    }

    /// <summary>A parser of a picture string.</summary>
    /// <param name="text">The picture string.</param>
    /// <param name="picture">The picture, <see langword="null"/> when the string is not valid.</param>
    /// <param name="problem">The rule that is broken, <see langword="null"/> when the string is valid.</param>
    /// <returns><see langword="true"/> when the string is valid.</returns>
    internal delegate bool Parser(string text, out T? picture, out string? problem);
}
