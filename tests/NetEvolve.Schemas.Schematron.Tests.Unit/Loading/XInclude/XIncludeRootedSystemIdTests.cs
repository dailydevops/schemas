namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

public class XIncludeRootedSystemIdTests
{
    [Test]
    [Arguments("/data/root.xml", null)]
    [Arguments("file:///data/root.xml", "file:///data/root.xml")]
    public async Task SystemId_BaseUri_IsOnlyAnAbsoluteUri(string systemId, string? expected)
    {
        var outcome = Run(Doc(string.Empty), new FakeResources(), systemId: systemId);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Document.FirstChild.BaseUri?.OriginalString).IsEqualTo(expected);
    }
}
