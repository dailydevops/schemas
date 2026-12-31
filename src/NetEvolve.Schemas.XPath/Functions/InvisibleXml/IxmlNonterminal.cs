namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>A reference to a nonterminal, with the mark of the reference (<c>\0</c> for none).</summary>
internal sealed class IxmlNonterminal(string name, char mark) : IxmlTerm
{
    internal string Name { get; } = name;

    internal char Mark { get; } = mark;
}
