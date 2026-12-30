namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.XQuery.Api;

/// <summary>The QT3 conformance run enumerates only the language levels that own a committed baseline.</summary>
public class Qt3Xq10TestSetLevelTests
{
    [Test]
    public async Task TestSets_CoverOnlyLevelsWithABaseline()
    {
        var levels = new HashSet<XQueryVersion>();
        foreach (var testSet in Qt3Xq10ConformanceTests.TestSets())
        {
            _ = levels.Add(testSet().Item1);
        }

        await Assert.That(levels.Contains(XQueryVersion.V10)).IsTrue();
        await Assert.That(levels.Contains(XQueryVersion.V30)).IsTrue();
        await Assert.That(levels.Contains(XQueryVersion.V31)).IsFalse();
        await Assert.That(levels.Contains(XQueryVersion.V40)).IsFalse();
    }
}
