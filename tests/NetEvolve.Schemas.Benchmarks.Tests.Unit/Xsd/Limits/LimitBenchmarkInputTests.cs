namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.Xsd.Limits;

using System.Text;
using NetEvolve.Schemas.Benchmarks.Xsd.Limits;

/// <summary>The hostile inputs of the limit benchmarks (#399) are generated, so their size and depth must be exact.</summary>
public class LimitBenchmarkInputTests
{
    [Test]
    [Arguments(1)]
    [Arguments(128)]
    [Arguments(512)]
    public async Task Nested_HasExactlyTheRequestedDepth(int depth)
    {
        var text = Encoding.UTF8.GetString(LimitBenchmarkInput.Nested(depth));

        await Assert.That(Count(text, "<n>")).IsEqualTo(depth - 1);
        await Assert.That(Count(text, "<n/>")).IsEqualTo(1);
        await Assert.That(Count(text, "</n>")).IsEqualTo(depth - 1);
    }

    [Test]
    [Arguments(100L)]
    [Arguments(4_096L)]
    [Arguments(1_000_001L)]
    public async Task Padded_HasExactlyTheRequestedLength(long length)
    {
        var bytes = LimitBenchmarkInput.Padded(length);

        await Assert.That(bytes.LongLength).IsEqualTo(length);
        await Assert.That(bytes[0]).IsEqualTo((byte)'<');
    }

    [Test]
    public async Task Padded_StaysFarBelowTheNodeCountLimit_AtTheDefaultInputSize()
    {
        // The reader refuses more than 10,000,000 nodes; the input size benchmark must reach the size limit first.
        var text = Encoding.UTF8.GetString(LimitBenchmarkInput.Padded(1_000_000));
        var nodesPerMegabyte = Count(text, "<n>");
        var atDefault = nodesPerMegabyte * (ValidationLimits.Default.MaxInputSize / 1_000_000 + 1) * 2;

        await Assert.That(atDefault).IsLessThan(10_000_000);
        await Assert.That(nodesPerMegabyte).IsGreaterThan(1_000);
    }

    [Test]
    public async Task Nested_RejectsDepthBelowOne()
    {
        await Assert.That(() => LimitBenchmarkInput.Nested(0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Padded_RejectsLengthBelowTheEnvelope()
    {
        await Assert.That(() => LimitBenchmarkInput.Padded(6)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Schema_DeclaresTheRecursiveElement()
    {
        await Assert.That(LimitBenchmarkInput.Schema).Contains("maxOccurs=\"unbounded\"");
    }

    private static int Count(string text, string needle)
    {
        var count = 0;
        for (
            var at = text.IndexOf(needle, StringComparison.Ordinal);
            at >= 0;
            at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal)
        )
        {
            count++;
        }

        return count;
    }
}
