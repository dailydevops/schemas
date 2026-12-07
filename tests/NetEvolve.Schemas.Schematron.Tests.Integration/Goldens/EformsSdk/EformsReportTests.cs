namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.EformsSdk;

public class EformsReportTests
{
    private const string Header = "<svrl:schematron-output xmlns:svrl=\"http://purl.oclc.org/dsdl/svrl\"";

    [Test]
    [Arguments("eforms-29")]
    [Arguments("eforms-X01")]
    public async Task Parse_ReportWithPhase_ExposesThePhaseNamedByTheReport(string phase) =>
        await Assert.That(EformsReport.Parse($"{Header} phase=\"{phase}\"/>").Phase).IsEqualTo(phase);

    [Test]
    public async Task Parse_ReportWithoutPhase_HasNoPhase() =>
        await Assert.That(EformsReport.Parse($"{Header}/>").Phase).IsNull();

    [Test]
    [Arguments("/can:ContractAwardNotice/cbc:ID")]
    [Arguments("/ContractAwardNotice/cbc:ID")]
    public async Task Parse_RootLocationWithOrWithoutPrefix_GivesTheSameLocation(string location)
    {
        var report = EformsReport.Parse(
            $"{Header} phase=\"eforms-29\"><svrl:active-pattern id=\"EFORMS-validation-stage-1a\"/>"
                + $"<svrl:failed-assert id=\"R-1\" role=\"ERROR\" location=\"{location}\"><svrl:text>t</svrl:text></svrl:failed-assert>"
                + "</svrl:schematron-output>"
        );

        await Assert.That(report.Findings[0].Location).IsEqualTo("/ContractAwardNotice/cbc:ID");
    }
}
