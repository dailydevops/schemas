namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary><c>fn:contains</c> (Functions and Operators 1.0, 7.5.1): whether the first string holds the second; always true for a zero-length second string.</summary>
internal sealed class ContainsFunction : SearchTestFunction
{
    /// <summary>Initializes a new instance of the <see cref="ContainsFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence.</param>
    public ContainsFunction(bool xpath4 = false)
        : base("contains", xpath4) { }

    /// <inheritdoc />
    protected override bool Test(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        text.IndexOf(value, StringComparison.Ordinal) >= 0;

    /// <inheritdoc />
    protected override bool Test(ReadOnlySpan<char> text, ReadOnlySpan<char> value, XPathCollation collation) =>
        collation.TryFind(text, value, out _, out _);
}
