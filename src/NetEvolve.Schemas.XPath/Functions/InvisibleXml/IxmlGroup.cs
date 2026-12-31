namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>A parenthesized choice of alternatives.</summary>
internal sealed class IxmlGroup : IxmlTerm
{
    internal List<List<IxmlTerm>> Alts { get; } = [];
}
