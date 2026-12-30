namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>A literal string; the mark is <c>^</c>, <c>-</c> (hidden), or <c>\0</c>.</summary>
internal sealed class IxmlLiteral(string text, char mark, bool isHex) : IxmlTerm
{
    internal string Text { get; } = text;

    internal char Mark { get; } = mark;

    /// <summary>Gets a value indicating whether the source spelled the character as a hexadecimal number.</summary>
    internal bool IsHex { get; } = isHex;
}
