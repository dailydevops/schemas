namespace NetEvolve.Schemas.Benchmarks.XPath.Core;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The regular-expression functions with literal patterns, as code-list and format rules of a rule host use them:
/// <c>matches</c>, <c>replace</c>, and <c>tokenize</c> on short values of the benchmark invoice.
/// </summary>
#pragma warning disable CA1515, CA1001 // BenchmarkDotNet requires public, unsealed benchmark classes; GlobalCleanup disposes the context
public class XPathRegexBenchmarks
#pragma warning restore CA1515, CA1001
{
    private readonly XPathExpression[] _expressions =
    [
        XPathExpression.Compile("matches(/Invoice/ID, '^[A-Z0-9-]+$')"),
        XPathExpression.Compile("matches(/Invoice/DocumentCurrencyCode, '^[A-Z]{3}$', 'i')"),
        XPathExpression.Compile("matches(/Invoice/Seller/VatId, '^[A-Z]{2}[0-9A-Z]{2,12}$')"),
        XPathExpression.Compile("replace(/Invoice/ID, '[^0-9]', '')"),
        XPathExpression.Compile("count(tokenize(/Invoice/Seller/Name, '\\s+'))"),
    ];
    private readonly XPathEvaluationContext _context = new();

    /// <summary>Sets the context item to the benchmark invoice.</summary>
    [GlobalSetup]
    public void Setup() =>
        _context.SetContextItem(XdmItem.FromNode(XPathBenchmarkDocument.Root(XPathBenchmarkDocument.LoadTree())));

    /// <summary>Releases the context.</summary>
    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    /// <summary>Evaluates the literal-pattern regex calls.</summary>
    /// <returns>The total number of result items.</returns>
    [Benchmark]
    public int LiteralPatterns()
    {
        var count = 0;
        foreach (var expression in _expressions)
        {
            count += expression.Evaluate(_context).Count;
        }

        return count;
    }
}
