namespace NetEvolve.Schemas.XQuery.Construction.Computed;

using System;

/// <summary>The reserved words that a name in a computed constructor must write as a QName literal from XQuery 4.0 on, because the bare word is an operator of the grammar.</summary>
internal static class ComputedNameKeywords
{
    // The words of the binary operators: after the keyword of a constructor they read as an operator on the step that the keyword names. Every other
    // word, such as `if`, `in`, `text`, `at`, or `return`, is an ordinary name there (XQuery 4.0, names that are no longer reserved).
    private static readonly string[] Words =
    [
        "and",
        "castable",
        "cast",
        "div",
        "eq",
        "except",
        "ge",
        "gt",
        "idiv",
        "instance",
        "intersect",
        "is",
        "le",
        "lt",
        "mod",
        "ne",
        "or",
        "to",
        "treat",
        "union",
    ];

    /// <summary>Gets a value that tells whether a bare name is a reserved word that a 4.0 constructor does not accept as a name.</summary>
    /// <param name="name">The name as written.</param>
    /// <returns><see langword="true"/> for an unprefixed keyword.</returns>
    public static bool IsKeyword(ReadOnlySpan<char> name)
    {
        foreach (var word in Words)
        {
            if (name.SequenceEqual(word.AsSpan()))
            {
                return true;
            }
        }

        return false;
    }
}
