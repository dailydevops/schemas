namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>The grammar of Invisible XML 1.0 as a tree: the rules, each with its alternatives of terms.</summary>
internal sealed class IxmlGrammar
{
    /// <summary>Gets the rules in source order; the first one is the start rule.</summary>
    internal List<IxmlRule> Rules { get; } = [];
}
