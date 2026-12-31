namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>A repetition: zero or more (<c>*</c>, <c>**</c>) or one or more (<c>+</c>, <c>++</c>) of a factor, with an optional separator.</summary>
internal sealed class IxmlRepeat(IxmlTerm factor, IxmlTerm? separator, bool atLeastOne) : IxmlTerm
{
    internal IxmlTerm Factor { get; } = factor;

    internal IxmlTerm? Separator { get; } = separator;

    internal bool AtLeastOne { get; } = atLeastOne;
}
