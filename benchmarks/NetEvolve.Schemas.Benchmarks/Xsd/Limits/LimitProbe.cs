namespace NetEvolve.Schemas.Benchmarks.Xsd.Limits;

using System.Diagnostics;
using System.Globalization;

/// <summary>
/// The informational measurements of #399 that BenchmarkDotNet cannot take: stack use and peak working set. A probe
/// validates one instance on a thread with the 1 MB stack ceiling and prints the outcome and the peak working set of
/// its process; a sweep runs one probe process per depth, because a stack overflow ends the process.
/// </summary>
internal static class LimitProbe
{
    private const int StackCeilingBytes = 1024 * 1024;
    private const double BytesPerMegabyte = 1024 * 1024;

    /// <summary>Runs one probe in this process.</summary>
    /// <param name="kind"><c>depth</c> (nesting depth) or <c>size</c> (input bytes).</param>
    /// <param name="amount">The depth or the size.</param>
    /// <param name="output">The writer for the result line.</param>
    /// <returns>The exit code.</returns>
    public static int Run(string kind, long amount, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var limits = ValidationLimits.Default;
        byte[] instance;
        switch (kind)
        {
            case "depth":
                limits = limits.WithMaxDepth(
                    (int)Math.Min(Math.Max(amount, limits.MaxDepth), ValidationLimits.MaxDepthCeiling)
                );
                instance = LimitBenchmarkInput.Nested((int)amount);
                break;
            case "size":
                instance = LimitBenchmarkInput.Padded(amount);
                break;
            default:
                output.WriteLine("unknown probe kind");
                return 2;
        }

        var issues = LimitValidators.ValidateOnStack(LimitValidators.Create(limits), instance, StackCeilingBytes);
        using var self = Process.GetCurrentProcess();
        output.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{kind} {amount} issues={issues} peakWorkingSetMB={self.PeakWorkingSet64 / BytesPerMegabyte:F1}"
            )
        );

        return 0;
    }

    /// <summary>Runs a probe process for each depth and size and prints one line each; a crashed process is a stack overflow.</summary>
    /// <param name="output">The writer.</param>
    /// <returns>The exit code.</returns>
    public static int Sweep(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var limits = ValidationLimits.Default;
        foreach (
            var depth in new[]
            {
                limits.MaxDepth / 2,
                limits.MaxDepth,
                1_000,
                2_000,
                4_000,
                8_000,
                ValidationLimits.MaxDepthCeiling,
            }
        )
        {
            Child("depth", depth, output);
        }

        foreach (var size in new[] { limits.MaxInputSize / 2, limits.MaxInputSize })
        {
            Child("size", size, output);
        }

        return 0;
    }

    private static void Child(string kind, long amount, TextWriter output)
    {
        var host = Environment.ProcessPath!;
        var assembly = typeof(LimitProbe).Assembly.Location;
        var arguments = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? $"\"{assembly}\" limits-probe {kind} {amount}"
            : $"limits-probe {kind} {amount}";
        using var child = Process.Start(
            new ProcessStartInfo(host, arguments) { RedirectStandardOutput = true, RedirectStandardError = true }
        )!;
        var text = child.StandardOutput.ReadToEnd().Trim();
        _ = child.StandardError.ReadToEnd();
        child.WaitForExit();
        output.WriteLine(
            child.ExitCode == 0
                ? text
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"{kind} {amount} crashed exit={child.ExitCode} (stack overflow at 1 MB)"
                )
        );
    }
}
