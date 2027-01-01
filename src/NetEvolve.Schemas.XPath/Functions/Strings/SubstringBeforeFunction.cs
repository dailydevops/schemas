namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>fn:substring-before</c> (Functions and Operators 1.0, 7.5.4): the part of the first string before the first occurrence of the
/// second; the zero-length string when the second is zero-length or does not occur.
/// </summary>
internal sealed class SubstringBeforeFunction : SearchFunction
{
    /// <summary>Initializes a new instance of the <see cref="SubstringBeforeFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence.</param>
    public SubstringBeforeFunction(bool xpath4 = false)
        : base("substring-before", xpath4) { }

    /// <inheritdoc />
    protected override void Search(ref XPathFunctionCall invocation, string text, string value)
    {
        var index = text.AsSpan().IndexOf(value.AsSpan(), StringComparison.Ordinal);
        Return(ref invocation, index <= 0 ? string.Empty : text.Substring(0, index));
    }

    /// <inheritdoc />
    protected override void Search(
        ref XPathFunctionCall invocation,
        string text,
        string value,
        XPathCollation collation
    )
    {
        var found = collation.TryFind(text.AsSpan(), value.AsSpan(), out var index, out _);
        Return(ref invocation, !found || index <= 0 ? string.Empty : text.Substring(0, index));
    }
}
