using NetEvolve.Schemas.Conformance.Figures;

// dotnet run --project tests/NetEvolve.Schemas.Conformance.Report -- --report <folder> [--check] [--framework net10.0] [--root <repo>] [--blocks <id,id,...>]
var options = new Dictionary<string, string>(StringComparer.Ordinal);
var check = false;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--check")
    {
        check = true;
    }
    else if (args[i].StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length)
    {
        options[args[i]] = args[++i];
    }
    else
    {
        Console.Error.WriteLine($"Unknown argument '{args[i]}'.");
        return 2;
    }
}

if (!options.TryGetValue("--report", out var report) || !Directory.Exists(report))
{
    Console.Error.WriteLine("--report <folder> must name the folder of the conformance report files.");
    return 2;
}

var root = options.GetValueOrDefault("--root") ?? Directory.GetCurrentDirectory();
var (texts, stale) = ConformanceFigures.Generate(
    root,
    ConformanceFigures.ReadReport(report, options.GetValueOrDefault("--framework") ?? "net10.0"),
    options.TryGetValue("--blocks", out var blocks)
        ? blocks.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
        : null
);

foreach (var block in stale)
{
    Console.WriteLine($"{block.Readme}: block '{block.Id}' is {(check ? "stale" : "refreshed")}");
    Console.WriteLine($"  - {block.Committed.ReplaceLineEndings("\n  - ")}");
    Console.WriteLine($"  + {block.Generated.ReplaceLineEndings("\n  + ")}");
}

if (check)
{
    return stale.Count == 0 ? 0 : 1;
}

foreach (var (path, text) in texts)
{
    File.WriteAllText(Path.Combine(root, path), text);
}

return 0;
