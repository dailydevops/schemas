namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.SuitePins;

/// <summary>The pin of the W3C XSLT 3.0 test suite: a commit, never a branch, with an archive checksum.</summary>
public class Xslt30ManifestTests
{
    [Test]
    public async Task Manifest_PinsOneCommitArchiveOfTheSuiteRepository_WithItsChecksumAndRoot()
    {
        var manifest = SuitePinFiles.Load("xslt30-test.json");
        var match = Regex.Match(
            manifest.SourceUrl.ToString(),
            "^https://github\\.com/w3c/xslt30-test/archive/([0-9a-f]{40})\\.zip$"
        );

        await Assert.That(manifest.Key).IsEqualTo("xslt30-test");
        await Assert.That(match.Success).IsTrue();
        await Assert.That(manifest.SubPath).IsEqualTo($"xslt30-test-{match.Groups[1].Value}");
        await Assert.That(Regex.IsMatch(manifest.Sha256, "^[0-9a-f]{64}$")).IsTrue();
    }
}
