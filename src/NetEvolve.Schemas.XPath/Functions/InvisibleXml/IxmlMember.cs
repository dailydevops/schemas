namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

/// <summary>A member of a character set.</summary>
internal readonly struct IxmlMember(
    IxmlMemberKind kind,
    string text,
    int from,
    int to,
    bool fromIsHex = false,
    bool toIsHex = false
)
{
    /// <summary>Gets the kind of the member.</summary>
    internal IxmlMemberKind Kind { get; } = kind;

    /// <summary>Gets the string, or the class code.</summary>
    internal string Text { get; } = text;

    /// <summary>Gets the first character of a range, or the one character of a hex member.</summary>
    internal int From { get; } = from;

    /// <summary>Gets the last character of a range.</summary>
    internal int To { get; } = to;

    /// <summary>Gets a value indicating whether the source spelled the start of a range in hexadecimal.</summary>
    internal bool FromIsHex { get; } = fromIsHex;

    /// <summary>Gets a value indicating whether the source spelled the end of a range in hexadecimal.</summary>
    internal bool ToIsHex { get; } = toIsHex;
}
