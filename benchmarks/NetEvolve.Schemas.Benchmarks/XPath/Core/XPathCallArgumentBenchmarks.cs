namespace NetEvolve.Schemas.Benchmarks.XPath.Core;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The per-call overhead of a function call with one to four arguments. The arguments are context-dependent but cheap
/// (<c>position()</c>, <c>last()</c>, <c>name()</c>), so the cost is dominated by the argument buffer and the call itself.
/// </summary>
#pragma warning disable CA1515, CA1001 // BenchmarkDotNet requires public, unsealed benchmark classes; GlobalCleanup disposes the context
public class XPathCallArgumentBenchmarks
#pragma warning restore CA1515, CA1001
{
    private const int Calls = 1000;

    private readonly XPathExpression _one = XPathExpression.Compile("string(position())");
    private readonly XPathExpression _two = XPathExpression.Compile("concat(position(), last())");
    private readonly XPathExpression _three = XPathExpression.Compile("concat(position(), last(), position())");
    private readonly XPathExpression _four = XPathExpression.Compile("concat(position(), last(), position(), last())");
    private readonly XPathEvaluationContext _context = new();

    /// <summary>Sets the context item.</summary>
    [GlobalSetup]
    public void Setup() =>
        _context.SetContextItem(XdmItem.FromNode(XPathBenchmarkDocument.Root(XPathBenchmarkDocument.LoadTree())));

    /// <summary>A call with one argument.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int OneArgument() => Run(_one);

    /// <summary>A call with two arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int TwoArguments() => Run(_two);

    /// <summary>A call with three arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ThreeArguments() => Run(_three);

    /// <summary>A call with four arguments.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int FourArguments() => Run(_four);

    /// <summary>Releases the evaluation context.</summary>
    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    private int Run(XPathExpression expression)
    {
        var count = 0;
        for (var i = 0; i < Calls; i++)
        {
            count += expression.Evaluate(_context).Count;
        }

        return count;
    }
}
