namespace NetEvolve.Schemas.Xsd.Tests.Integration.InstanceTests;

using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>The label of the row that the instance tests of XSD 1.0 and XSD 1.1 publish in the job summary, beside the row of the whole suite and the row of the schema tests.</summary>
internal static class InstanceRateReport
{
    /// <summary>The package label of the row of XSD 1.0.</summary>
    public const string Package = XstsRateReport.Package + " XSTS 1.0 instance tests";

    /// <summary>The package label of the row of XSD 1.1, so the rate of each version is reported on its own.</summary>
    public const string Package11 = XstsRateReport.Package + " XSTS 1.1 instance tests";
}
