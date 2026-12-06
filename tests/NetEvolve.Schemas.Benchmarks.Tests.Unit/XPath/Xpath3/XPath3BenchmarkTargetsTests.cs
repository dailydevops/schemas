namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.XPath.Xpath3;

using NetEvolve.Schemas.Benchmarks.Gate;

/// <summary>
/// The XPath 3.x benchmarks (XP-72) and their recorded targets. The benchmark project targets only the newest runtimes,
/// so the benchmark sources are scanned instead of referenced: a benchmark is a method that follows a
/// <c>[Benchmark]</c> attribute, and its name is <c>Type.Method</c> as in the report.
/// </summary>
public class XPath3BenchmarkTargetsTests
{
    private const string BenchmarkFolder = "benchmarks/NetEvolve.Schemas.Benchmarks/XPath/Xpath3";
    private const string TargetFile = "benchmarks/targets/xpath3.json";

    [Test]
    public async Task Targets_HaveOneEntryPerBenchmark_AndNoOther(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expected = Scan().OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var entries = TargetReader.Read(
            await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), TargetFile), cancellationToken)
        );

        await Assert.That(expected).IsNotEmpty();
        await Assert
            .That(entries.Select(t => t.Name).OrderBy(name => name, StringComparer.Ordinal))
            .IsEquivalentTo(expected);
    }

    [Test]
    public async Task Targets_RecordThroughputAndAllocation_ForEveryEntry(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var entries = TargetReader.Read(
            await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), TargetFile), cancellationToken)
        );

        await Assert.That(entries.Where(t => t.MeanNs <= 0 || t.AllocatedBytes <= 0)).IsEmpty();
    }

    private static List<string> Scan()
    {
        var names = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), BenchmarkFolder), "*.cs"))
        {
            string? type = null;
            var benchmark = false;
            foreach (var line in File.ReadLines(file).Select(l => l.Trim()))
            {
                if (line.StartsWith("public class ", StringComparison.Ordinal))
                {
                    type = line["public class ".Length..].Split([' ', ':', '{', '('])[0];
                }
                else if (line.StartsWith("[Benchmark", StringComparison.Ordinal))
                {
                    benchmark = true;
                }
                else if (benchmark && line.StartsWith("public ", StringComparison.Ordinal))
                {
                    var paren = line.IndexOf('(', StringComparison.Ordinal);
                    names.Add($"{type}.{line[..paren].Split(' ')[^1]}");
                    benchmark = false;
                }
            }
        }

        return names;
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
