namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>The counts of a run of the XQuery 1.0 selection.</summary>
/// <param name="Included">The cases that run.</param>
/// <param name="Excluded">The cases that an entry of the exclusion list removes.</param>
/// <param name="NotApplicable">The cases that are not XQuery 1.0 cases by their spec dependency.</param>
/// <param name="Passing">The included cases that pass.</param>
/// <param name="Baselined">The included cases that do not pass and that the baseline lists.</param>
/// <param name="Regressions">The included cases that fail and that the baseline does not list.</param>
/// <param name="UnexpectedPasses">The included cases that pass and that the baseline lists.</param>
internal sealed record Qt3Xq10Counts(
    int Included,
    int Excluded,
    int NotApplicable,
    int Passing,
    int Baselined,
    int Regressions,
    int UnexpectedPasses
)
{
    /// <summary>Formats the counts for the log and the pull request.</summary>
    /// <returns>One line.</returns>
    public override string ToString() =>
        $"included {Included}, excluded {Excluded}, not applicable {NotApplicable}, passing {Passing}, baselined {Baselined}, regressions {Regressions}, unexpected passes {UnexpectedPasses}";
}
