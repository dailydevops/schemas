namespace NetEvolve.Schemas.Xml.Tests.Unit.Constraints;

using static NetEvolve.Schemas.Xml.Tests.Unit.Constraints.ConstraintHarness;

/// <summary>An end tag must repeat the prefix and the local name of the open element, whichever way the reader compares them.</summary>
public class EndTagNameMatchTests
{
    [Test]
    public async Task PrefixedEndTag_SamePrefixAndLocalName_IsWellFormed() =>
        await IsWellFormed("<a:r xmlns:a=\"u\"><a:r/></a:r>");

    [Test]
    public async Task PrefixedEndTag_OtherPrefixForTheSameNamespace_IsFatalXml0005() =>
        await ReportsFatal("<a:r xmlns:a=\"u\" xmlns:b=\"u\"></b:r>", "XML0005");

    [Test]
    public async Task PrefixedEndTag_OtherLocalNameWithTheSamePrefix_IsFatalXml0005() =>
        await ReportsFatal("<a:r xmlns:a=\"u\"><a:s/></a:s>", "XML0005");

    [Test]
    public async Task UnprefixedEndTag_ForAPrefixedStartTag_IsFatalXml0005() =>
        await ReportsFatal("<a:r xmlns:a=\"u\"></r>", "XML0005");

    [Test]
    public async Task PrefixedEndTag_ForAnUnprefixedStartTag_IsFatalXml0005() =>
        await ReportsFatal("<r xmlns:a=\"u\"><a:r/></a:r>", "XML0005");
}
