namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>An inclusion or exclusion (<c>~</c>) of characters.</summary>
internal sealed class IxmlCharSet(bool isExclusion, char mark) : IxmlTerm
{
    internal bool IsExclusion { get; } = isExclusion;

    internal char Mark { get; } = mark;

    internal List<IxmlMember> Members { get; } = [];
}
