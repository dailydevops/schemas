namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Limits;

/// <summary>A run whose evaluations charge a work budget; the build attaches one budget to the runs of its static evaluations.</summary>
internal interface IWorkBudgetRun : IQueryRun
{
    /// <summary>Gets or sets the work budget that every evaluation of the run charges; <see langword="null"/> for none.</summary>
    XPathWorkBudget? WorkBudget { get; set; }
}
