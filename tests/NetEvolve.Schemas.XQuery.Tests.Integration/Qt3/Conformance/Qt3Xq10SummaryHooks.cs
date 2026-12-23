namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.Conformance.Reporting;

/// <summary>Writes the rate row of the QT3 XQuery 1.0 run to the job summary.</summary>
internal static class Qt3Xq10SummaryHooks
{
    /// <summary>Flushes the collected rate rows after the last test of the session.</summary>
    [After(TestSession)]
    public static void PublishConformanceRate() => ConformanceRateReporter.Flush();
}
