namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.Schematron.Streaming;

using NetEvolve.Schemas.Benchmarks.Gate;

/// <summary>The streaming memory benchmark and its recorded targets, in a file of its own.</summary>
public class SchematronStreamingBenchmarkTargetsTests
{
    private const string BenchmarkFile =
        "benchmarks/NetEvolve.Schemas.Benchmarks/Schematron/Streaming/StreamedSourceMemoryBenchmarks.cs";
    private const string TargetFile = "benchmarks/targets/schematron-streaming.json";

    [Test]
    public async Task Targets_CoverEachModeAtBothSizes_AndNothingElse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string[] expected =
        [
            "StreamedSourceMemoryBenchmarks.Streamed(Items=10000)",
            "StreamedSourceMemoryBenchmarks.Streamed(Items=100000)",
            "StreamedSourceMemoryBenchmarks.Tree(Items=10000)",
            "StreamedSourceMemoryBenchmarks.Tree(Items=100000)",
        ];

        var entries = await ReadTargets(cancellationToken);

        await Assert.That(entries.Select(t => t.Name)).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Targets_AreAllocationBudgets_WithoutARatioToSystemXml(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var entry in await ReadTargets(cancellationToken))
        {
            await Assert.That(entry.BaselineRatio).IsNull().Because(entry.Name);
            await Assert.That(entry.AllocatedBytes).IsGreaterThan(0).Because(entry.Name);
        }
    }

    [Test]
    [Arguments("Streamed")]
    [Arguments("Tree")]
    public async Task Allocation_PerItem_IsTheSameAtBothSizes_ForEachMode(
        string mode,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = (await ReadTargets(cancellationToken)).ToDictionary(t => t.Name, t => t.AllocatedBytes);

        var small = bytes[$"StreamedSourceMemoryBenchmarks.{mode}(Items=10000)"] / 10_000d;
        var large = bytes[$"StreamedSourceMemoryBenchmarks.{mode}(Items=100000)"] / 100_000d;

        // The total allocation is linear in the input in both modes; only the live heap differs (checked by StreamedMemoryTests).
        await Assert.That(large).IsBetween(small * 0.9, small * 1.1);
    }

    [Test]
    public async Task Benchmark_HasBothModesAndBothSizes_AndNoBaselineMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var code = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), BenchmarkFile), cancellationToken);

        await Assert.That(code).Contains("[Params(10_000, 100_000)]");
        await Assert.That(code).Contains("public bool Streamed()");
        await Assert.That(code).Contains("public bool Tree()");
        await Assert.That(code).DoesNotContain("Baseline = true");
    }

    private static async Task<IReadOnlyList<BenchmarkTarget>> ReadTargets(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return TargetReader.Read(
            await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), TargetFile), cancellationToken)
        );
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Schemas.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Repository root (Schemas.slnx) not found.");
    }
}
