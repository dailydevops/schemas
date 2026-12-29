namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

/// <summary>The baseline directory and the rate label of each language level; no network.</summary>
public class Qt3Xq10SuiteTests
{
    [Test]
    [Arguments(XQueryVersion.V10, "qt3-xq10")]
    [Arguments(XQueryVersion.V30, "qt3-xq30")]
    [Arguments(XQueryVersion.V31, "qt3-xq31")]
    public async Task BaselineDirectoryOf_Level_IsTheDirectoryOfThatLevel(XQueryVersion level, string name) =>
        await Assert.That(Path.GetFileName(Qt3Xq10Suite.BaselineDirectoryOf(level))).IsEqualTo(name);

    [Test]
    [Arguments(XQueryVersion.V10, "NetEvolve.Schemas.XQuery XQuery 1.0")]
    [Arguments(XQueryVersion.V30, "NetEvolve.Schemas.XQuery XQuery 3.0")]
    [Arguments(XQueryVersion.V31, "NetEvolve.Schemas.XQuery XQuery 3.1")]
    public async Task LabelOf_Level_IsTheRateRowOfThatLevel(XQueryVersion level, string label) =>
        await Assert.That(Qt3Xq10ConformanceTests.LabelOf(level)).IsEqualTo(label);
}
