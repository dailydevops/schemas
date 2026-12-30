namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>An optional factor (<c>?</c>).</summary>
internal sealed class IxmlOption(IxmlTerm factor) : IxmlTerm
{
    internal IxmlTerm Factor { get; } = factor;
}
