namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.Xml.Limits;

using NetEvolve.Schemas.Benchmarks.Gate;

/// <summary>The default limit benchmarks of the reader and DTD validator (#399) and their recorded targets: one entry per benchmark method, no other entry.</summary>
public class DefaultLimitBenchmarkTargetsTests
{
    private const string BenchmarkFolder = "benchmarks/NetEvolve.Schemas.Benchmarks/Xml/Limits";
    private const string TargetFile = "benchmarks/targets/xml-limits.json";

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

    private static List<string> Scan()
    {
        var names = new List<string>();
        var folder = Path.Combine(RepositoryRoot(), BenchmarkFolder);
        foreach (var file in Directory.GetFiles(folder, "*Benchmarks.cs"))
        {
            string? type = null;
            var pending = false;
            foreach (var line in File.ReadLines(file).Select(l => l.Trim()))
            {
                if (line.StartsWith("public class ", StringComparison.Ordinal))
                {
                    type = line["public class ".Length..].Split(' ')[0];
                }
                else if (line.StartsWith("[Benchmark", StringComparison.Ordinal))
                {
                    pending = true;
                }
                else if (pending && line.StartsWith("public ", StringComparison.Ordinal))
                {
                    names.Add($"{type}.{line[..line.IndexOf('(', StringComparison.Ordinal)].Split(' ')[^1]}");
                    pending = false;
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
