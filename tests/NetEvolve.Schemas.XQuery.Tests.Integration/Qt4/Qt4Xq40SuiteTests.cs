namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>The baseline directory, the suite pin, and the rate label of the level 4.0; no network.</summary>
public class Qt4Xq40SuiteTests
{
    [Test]
    public async Task BaselineDirectoryOf_V40_IsTheQt4Directory() =>
        await Assert.That(Path.GetFileName(Qt3Xq10Suite.BaselineDirectoryOf(XQueryVersion.V40))).IsEqualTo("qt4-xq40");

    [Test]
    public async Task LabelOf_V40_IsTheRateRowOfXQuery40() =>
        await Assert
            .That(Qt3Xq10ConformanceTests.LabelOf(XQueryVersion.V40))
            .IsEqualTo("NetEvolve.Schemas.XQuery XQuery 4.0");
}
