namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>One rule: a nonterminal name, its mark, and the alternatives.</summary>
internal sealed class IxmlRule(string name, char mark)
{
    /// <summary>Gets the name of the nonterminal.</summary>
    internal string Name { get; } = name;

    /// <summary>Gets the mark: <c>^</c> (element, the default, here <c>\0</c>), <c>-</c> (hidden), or <c>@</c> (attribute).</summary>
    internal char Mark { get; } = mark;

    /// <summary>Gets the alternatives.</summary>
    internal List<List<IxmlTerm>> Alts { get; } = [];
}
