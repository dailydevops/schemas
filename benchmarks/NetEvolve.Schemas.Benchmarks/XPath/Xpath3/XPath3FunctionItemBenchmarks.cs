namespace NetEvolve.Schemas.Benchmarks.XPath.Xpath3;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// XPath 3.1 function items, maps, and arrays (XP-72): dynamic calls of an inline function, a named function reference, and a
/// partial application, <c>for-each</c> over a large sequence, map construction, <c>map:get</c>, the lookup operator,
/// <c>map:put</c> on a small and a large map, and array construction, positional access, <c>array:append</c>, and the wildcard
/// lookup. <c>System.Xml.XPath</c> has no such feature, so there is no baseline; the first recorded value is the target.
/// <see cref="Setup"/> checks once that every expression yields its expected item count before the first measurement.
/// </summary>
#pragma warning disable CA1515, CA1001 // BenchmarkDotNet requires public, unsealed benchmark classes; GlobalCleanup disposes the context
public class XPath3FunctionItemBenchmarks
#pragma warning restore CA1515, CA1001
{
    private const int Calls = 100;
    private const string LargeMap = "map:merge(for $i in 1 to 1000 return map{string($i): $i})";
    private const string LargeArray = "array{1 to 1000}";

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
        .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
        .Build();

    private readonly (CompiledExpression Expression, int Expected)[] _all;
    private readonly (CompiledExpression Expression, int Expected) _inline = Compile(
        "(function($x as xs:integer) as xs:integer { $x * 2 })(21)",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _named = Compile("(abs#1)(-21)", 1);
    private readonly (CompiledExpression Expression, int Expected) _partial = Compile(
        "let $f := substring(?, 2) return $f('abcdef')",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _forEach = Compile(
        "for-each(1 to 10000, function($x) { $x + 1 })",
        10000
    );
    private readonly (CompiledExpression Expression, int Expected) _mapConstruct = Compile(
        "map:size(map{'a': 1, 'b': 2, 'c': 3, 'd': 4, 'e': 5, 'f': 6, 'g': 7, 'h': 8})",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _mapGet = Compile(
        $"let $m := {LargeMap} return (1 to 1000) ! map:get($m, string(.))",
        1000
    );
    private readonly (CompiledExpression Expression, int Expected) _mapLookup = Compile(
        $"let $m := {LargeMap} return (1 to 1000) ! $m(string(.))",
        1000
    );

    // The keys are multiples of 2^15 on purpose: a collision in the root of the map's hash trie allocates one more node and fails the
    // allocation gate. The hash of an integer key does not change between processes and these four differ first in bit 15 or 16, so
    // the seeded mix (an odd multiplication, then h ^ (h >> 15)) puts them into different root slots for every seed. String keys
    // cannot do that, because .NET randomizes their hash per process.
    private readonly (CompiledExpression Expression, int Expected) _mapPutSmall = Compile(
        "let $m := map{32768: 1, 65536: 2, 98304: 3} return map:size(map:put($m, 131072, 4))",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _mapPutLarge = Compile(
        $"let $m := {LargeMap} return map:size(map:put($m, 'x', 4))",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _arrayConstruct = Compile(
        "array:size([1, 2, 3, 4, 5, 6, 7, 8])",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _arrayAccess = Compile(
        $"let $a := {LargeArray} return (1 to 1000) ! $a(.)",
        1000
    );
    private readonly (CompiledExpression Expression, int Expected) _arrayAppend = Compile(
        $"let $a := {LargeArray} return array:size(array:append($a, 1001))",
        1
    );
    private readonly (CompiledExpression Expression, int Expected) _arrayWildcard = Compile(
        $"let $a := {LargeArray} return $a?*",
        1000
    );
    private readonly XPathEvaluationContext _context = new();

    /// <summary>Initializes the benchmark and lists every compiled expression for the setup check.</summary>
    public XPath3FunctionItemBenchmarks() =>
        _all = [
            _inline,
            _named,
            _partial,
            _forEach,
            _mapConstruct,
            _mapGet,
            _mapLookup,
            _mapPutSmall,
            _mapPutLarge,
            _arrayConstruct,
            _arrayAccess,
            _arrayAppend,
            _arrayWildcard,
        ];

    /// <summary>Checks once that every expression yields its expected item count.</summary>
    [GlobalSetup]
    public void Setup()
    {
        foreach (var (expression, expected) in _all)
        {
            var count = expression.Evaluate(_context).Count;
            if (count != expected)
            {
                throw new InvalidOperationException($"{expression.Source}: expected {expected} items, got {count}.");
            }
        }
    }

    /// <summary>Call an inline function with a typed parameter.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int InlineFunctionCall() => Run(_inline);

    /// <summary>Call a named function reference.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int NamedFunctionReferenceCall() => Run(_named);

    /// <summary>Create a partial application and call it.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int PartialApplicationCall() => Run(_partial);

    /// <summary><c>fn:for-each</c> with an inline function over 10,000 items.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ForEachLargeSequence() => Run(_forEach);

    /// <summary>Construct a map of eight entries.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int MapConstruct() => Run(_mapConstruct);

    /// <summary>Build a 1,000-entry map and read every key with <c>map:get</c>.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int MapGet() => Run(_mapGet);

    /// <summary>Build a 1,000-entry map and read every key with the function-call lookup.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int MapLookup() => Run(_mapLookup);

    /// <summary><c>map:put</c> on a map of three entries.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int MapPutSmall() => Run(_mapPutSmall);

    /// <summary>Build a 1,000-entry map and <c>map:put</c> one more entry.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int MapPutLarge() => Run(_mapPutLarge);

    /// <summary>Construct an array of eight members.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ArrayConstruct() => Run(_arrayConstruct);

    /// <summary>Build a 1,000-member array and read every position.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ArrayPositionalAccess() => Run(_arrayAccess);

    /// <summary>Build a 1,000-member array and <c>array:append</c> one member.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ArrayAppend() => Run(_arrayAppend);

    /// <summary>Build a 1,000-member array and read all members with the wildcard lookup.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ArrayWildcardLookup() => Run(_arrayWildcard);

    /// <summary>Releases the evaluation context.</summary>
    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    private static (CompiledExpression, int) Compile(string expression, int expected)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V31, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"The expression does not parse: {diagnostic.Code}");
        }

        return
            ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                Statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            ) && compiled is not null
            ? (compiled, expected)
            : throw new InvalidOperationException($"The expression does not compile: {diagnostic.Code}");
    }

    private int Run((CompiledExpression Expression, int Expected) item)
    {
        var count = 0;
        for (var i = 0; i < Calls; i++)
        {
            count += item.Expression.Evaluate(_context).Count;
        }

        return count;
    }
}
