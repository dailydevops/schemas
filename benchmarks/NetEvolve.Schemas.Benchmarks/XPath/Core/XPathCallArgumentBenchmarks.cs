namespace NetEvolve.Schemas.Benchmarks.XPath.Core;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The per-call overhead of a function call with one to four arguments: <c>concat</c> and <c>substring</c> over the context item and
/// literals, so the cost is the argument buffer, the conversion, and the call, not a path walk.
/// </summary>
#pragma warning disable CA1515, CA1001 // BenchmarkDotNet requires public, unsealed benchmark classes; GlobalCleanup disposes the context
public class XPathCallArgumentBenchmarks
#pragma warning restore CA1515, CA1001
{
    private const int Repeats = 100;

    private readonly XPathExpression _one = XPathExpression.Compile("string-length(.)");
    private readonly XPathExpression _two = XPathExpression.Compile("concat(., .)");
    private readonly XPathExpression _three = XPathExpression.Compile("substring(., 1, 3)");
    private readonly XPathExpression _four = XPathExpression.Compile("concat(., ., ., .)");
    private readonly XPathEvaluationContext _context = new();

    /// <summary>Sets the context item.</summary>
    [GlobalSetup]
    public void Setup() => _context.SetContextItem(XdmItem.FromString("invoice"));

    /// <summary>Calls a function with one argument.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Repeats)]
    public int CallOneArgument() => Run(_one);

    /// <summary>Calls a function with two arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Repeats)]
    public int CallTwoArguments() => Run(_two);

    /// <summary>Calls a function with three arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Repeats)]
    public int CallThreeArguments() => Run(_three);

    /// <summary>Calls a function with four arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Repeats)]
    public int CallFourArguments() => Run(_four);

    /// <summary>Releases the evaluation context.</summary>
    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    private int Run(XPathExpression expression)
    {
        var count = 0;
        for (var i = 0; i < Repeats; i++)
        {
            count += expression.Evaluate(_context).Count;
        }

        return count;
    }
}
