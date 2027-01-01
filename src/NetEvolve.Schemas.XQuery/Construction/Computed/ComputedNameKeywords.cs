namespace NetEvolve.Schemas.XQuery.Construction.Computed;

using System;

/// <summary>The reserved words that a name in a computed constructor must write as a QName literal from XQuery 4.0 on, because the bare word is an operator or a clause word of the grammar.</summary>
internal static class ComputedNameKeywords
{
    // The reserved words of XQuery 4.0, the literal terminals of the unreserved-name constraint of the pinned draft: the words that follow an operand in an
    // operator or a clause, and `but` and `trace`.
    // Every other word, such as `if`, `in`, `at`, or `text`, is an ordinary name after the keyword of a constructor again.
    private static readonly string[] Words =
    [
        "and",
        "but",
        "case",
        "div",
        "else",
        "eq",
        "except",
        "follows",
        "follows-or-is",
        "for",
        "ge",
        "gt",
        "idiv",
        "intersect",
        "is",
        "is-not",
        "le",
        "let",
        "lt",
        "mod",
        "ne",
        "or",
        "otherwise",
        "precedes",
        "precedes-or-is",
        "return",
        "satisfies",
        "to",
        "trace",
        "union",
        "where",
        "while",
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
