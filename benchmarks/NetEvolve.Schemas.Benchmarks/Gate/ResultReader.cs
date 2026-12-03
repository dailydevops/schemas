namespace NetEvolve.Schemas.Benchmarks.Gate;

using System.Text.Json;

/// <summary>
/// Reads a BenchmarkDotNet full JSON report. With <c>allowMissingMeasurement</c> a benchmark without measurement
/// (<c>Statistics</c> or <c>Mean</c> is null, e.g. a failed run) becomes a NaN mean and <c>-1</c> allocated bytes
/// instead of an exception; the summary renders it and the gate reports it as <c>MissingMeasurement</c>.
/// </summary>
internal static class ResultReader
{
    public static IReadOnlyList<BenchmarkResult> Read(string json, bool allowMissingMeasurement = false)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<BenchmarkResult>();
        foreach (var b in doc.RootElement.GetProperty("Benchmarks").EnumerateArray())
        {
            var missing = allowMissingMeasurement && !HasMeasurement(b);
            list.Add(
                new BenchmarkResult(
                    b.GetProperty("Type").GetString() ?? "",
                    b.GetProperty("Method").GetString() ?? "",
                    b.TryGetProperty("Parameters", out var p) ? p.GetString() ?? "" : "",
                    missing ? double.NaN : b.GetProperty("Statistics").GetProperty("Mean").GetDouble(),
                    missing ? -1 : b.GetProperty("Memory").GetProperty("BytesAllocatedPerOperation").GetInt64()
                )
            );
        }
        return list;
    }

    private static bool HasMeasurement(JsonElement b) =>
        b.TryGetProperty("Statistics", out var stats)
        && stats.ValueKind == JsonValueKind.Object
        && stats.TryGetProperty("Mean", out var mean)
        && mean.ValueKind == JsonValueKind.Number
        && b.TryGetProperty("Memory", out var memory)
        && memory.ValueKind == JsonValueKind.Object
        && memory.TryGetProperty("BytesAllocatedPerOperation", out var bytes)
        && bytes.ValueKind == JsonValueKind.Number;
}
