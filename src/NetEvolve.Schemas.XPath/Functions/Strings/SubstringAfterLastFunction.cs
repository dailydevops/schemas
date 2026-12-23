namespace NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary><c>fn:substring-after-last</c>: the part after the last occurrence; the zero-length string for a zero-length substring and when there is no occurrence.</summary>
internal sealed class SubstringAfterLastFunction : SubstringLastFunction
{
    /// <summary>Initializes a new instance of the <see cref="SubstringAfterLastFunction"/> class.</summary>
    public SubstringAfterLastFunction()
        : base("substring-after-last") { }

    /// <inheritdoc />
    protected override string Part(string text, bool emptyValue, int index, int length) =>
        emptyValue || index < 0 ? string.Empty : text.Substring(index + length);
}
