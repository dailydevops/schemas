namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>One entry of the exclusion list.</summary>
/// <param name="Kind">What is matched: <c>feature</c>, <c>xml-version</c>, <c>xsd-version</c>, <c>assertion</c>, <c>query</c>, <see langword="case"/>, <c>platform-case</c>, or <c>unicode-version</c>.</param>
/// <param name="Match">The matched dependency value, assertion kind, query pattern, or case id.</param>
/// <param name="Reason">Why the cases are excluded.</param>
/// <param name="Decision">The decision that allows the exclusion: <c>D5</c> of #2292, or the rule of the XPath runner it repeats.</param>
internal sealed record Qt3Xq10Rule(string Kind, string Match, string Reason, string Decision)
{
    /// <summary>Gets the text that an exclusion of a case carries.</summary>
    public string Text => $"{Kind} {Match}: {Reason} ({Decision})";
}
