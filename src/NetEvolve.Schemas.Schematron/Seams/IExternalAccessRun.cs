namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>A run that can deny every external resource for a stretch of evaluations (<c>xsl:evaluate</c> without <c>trusted="yes"</c>, #2897).</summary>
internal interface IExternalAccessRun : IQueryRun
{
    /// <summary>
    /// Gets or sets a value that tells whether the evaluations of the run are denied every external resource, whatever the resolver of the
    /// validator would serve; the denial is the uncatchable failure that a denying resolver gives.
    /// </summary>
    bool DeniesExternalResources { get; set; }
}
