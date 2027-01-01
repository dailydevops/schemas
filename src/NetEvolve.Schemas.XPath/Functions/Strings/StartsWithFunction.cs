namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary><c>fn:starts-with</c> (Functions and Operators 1.0, 7.5.2): whether the first string begins with the second; always true for a zero-length second string.</summary>
internal sealed class StartsWithFunction : SearchTestFunction
{
    /// <summary>Initializes a new instance of the <see cref="StartsWithFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence.</param>
    public StartsWithFunction(bool xpath4 = false)
        : base("starts-with", xpath4) { }

    /// <inheritdoc />
    protected override bool Test(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        text.StartsWith(value, StringComparison.Ordinal);

    /// <inheritdoc />
    protected override bool Test(ReadOnlySpan<char> text, ReadOnlySpan<char> value, XPathCollation collation) =>
        collation.StartsWith(text, value);
}
