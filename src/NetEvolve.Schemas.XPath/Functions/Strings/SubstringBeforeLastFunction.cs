namespace NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary><c>fn:substring-before-last</c>: the part before the last occurrence; the whole value for a zero-length substring, the zero-length string when there is no occurrence.</summary>
internal sealed class SubstringBeforeLastFunction : SubstringLastFunction
{
    /// <summary>Initializes a new instance of the <see cref="SubstringBeforeLastFunction"/> class.</summary>
    public SubstringBeforeLastFunction()
        : base("substring-before-last") { }

    /// <inheritdoc />
    protected override string Part(string text, bool emptyValue, int index, int length) =>
        emptyValue ? text
        : index <= 0 ? string.Empty
        : text.Substring(0, index);
}
