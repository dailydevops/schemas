namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Exclusions;

/// <summary>One excluded case of an XPath 3.0 or 3.1 selection, as listed in <c>Qt3/Exclusions/Xp3</c>.</summary>
/// <param name="CaseId">The case id, <c>&lt;test-set&gt;/&lt;case-name&gt;</c>.</param>
/// <param name="Reason">The reason the selector reports, one part per cause, <c>; </c>-separated.</param>
/// <param name="DefIds">The deferred features that are the reason, <c>,</c>-separated, for example <c>DEF-44</c>; empty when none is.</param>
internal sealed record Qt3Xp3ExclusionEntry(string CaseId, string Reason, string DefIds);
