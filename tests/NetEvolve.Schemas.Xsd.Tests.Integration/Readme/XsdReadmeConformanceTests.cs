namespace NetEvolve.Schemas.Xsd.Tests.Integration.Readme;

using NetEvolve.Schemas.Conformance.Figures;
using NetEvolve.Schemas.Testing.Readme;

/// <summary>
/// The conformance tables of src/NetEvolve.Schemas.Xsd/README.md are generated from the conformance run and the committed baselines
/// (tests/NetEvolve.Schemas.Conformance.Report); the tests check the structure only and pin no figure.
/// </summary>
public class XsdReadmeConformanceTests
{
    private const string Readme = "src/NetEvolve.Schemas.Xsd/README.md";

    [Test]
    [Arguments("xsd10")]
    [Arguments("xsd11")]
    public async Task Readme_HasAGeneratedTableWithTheThreeRows(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var block = ConformanceFigures.FindBlock(ReadmeSamples.ReadText(Readme), id);

        await Assert.That(block).IsNotNull();
        await Assert.That(block!).Contains("| Schema tests |");
        await Assert.That(block).Contains("| Instance tests |");
        await Assert.That(block).Contains("| Both |");
    }
}
