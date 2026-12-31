namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;

/// <summary>
/// The base of <c>fn:substring-before-last</c> and <c>fn:substring-after-last</c> (Functions and Operators 4.0): the part of the first
/// string before or after the last occurrence of the second, under an optional collation (an empty collation argument is the default
/// collation; FOCH0002 when it is not registered). Occurrences may overlap, and the last occurrence is the one that starts last. The
/// codepoint collation searches the code units with an ordinal comparison, which gives the same answer for valid strings and allocates nothing.
/// </summary>
internal abstract class SubstringLastFunction : Xpath4TextFunction, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="SubstringLastFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    protected SubstringLastFunction(string localName)
        : base(localName, 2, 3, [OptionalString, OptionalString, OptionalString]) { }

    /// <inheritdoc />
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);
        var text = Text(invocation.Arguments[0]);
        var value = Text(invocation.Arguments[1]);
        var (index, length) = value.Length == 0 ? (text.Length, 0) : Find(text, value, collation);
        Return(ref invocation, Part(text, value.Length == 0, index, length));
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Cuts the result out of the text.</summary>
    /// <param name="text">The first argument.</param>
    /// <param name="emptyValue">Whether the second argument is the zero-length string.</param>
    /// <param name="index">The index of the last occurrence; <c>-1</c> when there is none.</param>
    /// <param name="length">The length of the last occurrence in code units.</param>
    /// <returns>The result of the function.</returns>
    protected abstract string Part(string text, bool emptyValue, int index, int length);

    private static (int Index, int Length) Find(string text, string value, XPathCollation collation)
    {
        if (ReferenceEquals(collation, CodepointCollation.Instance))
        {
            return (text.LastIndexOf(value, StringComparison.Ordinal), value.Length);
        }

        if (collation is UnicodeCaseInsensitiveCollation)
        {
            // The collation lower-cases the whole text once, so that the Final_Sigma rule sees the characters before a match.
            return UnicodeCaseInsensitiveCollation.TryFindLast(text, value, out var last, out var span)
                ? (last, span)
                : (-1, 0);
        }

        // The collation reports the first match of the remaining text; the search goes on one code point behind the start of the last match.
        var index = -1;
        var length = 0;
        var offset = 0;
        while (
            offset <= text.Length && collation.TryFind(text.AsSpan(offset), value.AsSpan(), out var at, out var span)
        )
        {
            index = offset + at;
            length = span;
            offset = index + 1;
            if (offset < text.Length && char.IsLowSurrogate(text[offset]))
            {
                offset++;
            }
        }

        return (index, length);
    }
}
