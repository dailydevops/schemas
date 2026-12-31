namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>An insertion: text that the output holds without it being in the input.</summary>
internal sealed class IxmlInsertion(string text, bool isHex) : IxmlTerm
{
    internal string Text { get; } = text;

    internal bool IsHex { get; } = isHex;
}
