namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using NetEvolve.Schemas.Conformance.Reporting;

/// <summary>Writes the rate row of the XSLT 3.0 streaming run to the job summary.</summary>
internal static class Xslt30SummaryHooks
{
    /// <summary>Flushes the collected rate rows after the last test of the session.</summary>
    [After(TestSession)]
    public static void PublishConformanceRate() => ConformanceRateReporter.Flush();
}
