namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>The XQuery 1.0 selection of the pinned QT3 suite.</summary>
/// <param name="Cases">
/// The included cases in <see cref="Qt3Selection.Selected"/> and the cases that decision D5 or a host limit excludes, each with its reason, in
/// <see cref="Qt3Selection.Excluded"/>.
/// </param>
/// <param name="NotApplicable">The number of cases that are not XQuery 1.0 cases by their spec dependency; they are neither included nor excluded.</param>
internal sealed record Qt3Xq10Selection(Qt3Selection Cases, int NotApplicable);
