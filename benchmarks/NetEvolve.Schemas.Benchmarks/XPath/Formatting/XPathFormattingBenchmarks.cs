namespace NetEvolve.Schemas.Benchmarks.XPath.Formatting;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// The formatting functions with a constant picture string, as a report or a stylesheet calls them over many rows:
/// <c>format-dateTime</c>, <c>format-integer</c>, <c>format-number</c>, and the number parsing of <c>parse-json</c> and
/// <c>xml-to-json</c>. The functions exist in XPath 3.0 and 3.1 only, so the expressions are compiled with the internal parser and
/// compiler under 3.1. <c>System.Xml.XPath</c> has no such function, so there is no baseline.
/// </summary>
#pragma warning disable CA1515, CA1001 // BenchmarkDotNet requires public, unsealed benchmark classes; GlobalCleanup disposes the context
public class XPathFormattingBenchmarks
#pragma warning restore CA1515, CA1001
{
    private const int Calls = 1000;
    private const string Numbers = "[1, -2.5, 3e10, 0.125, 123456789012345, 1.5E-3, 42, 7.25]";

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    private readonly CompiledExpression _dateTime = Compile(
        "format-dateTime(xs:dateTime('2024-03-07T09:15:06.456'), '[FNn], [D1o] [MNn] [Y0001] at [H01]:[m01]:[s01].[f001] [Z01:01]')"
    );
    private readonly CompiledExpression _integer = Compile("format-integer(1234567, '#,##0')");
    private readonly CompiledExpression _integerWords = Compile("format-integer(1234, 'Ww;o')");
    private readonly CompiledExpression _number = Compile("format-number(1234567.891, '#,##0.00')");
    private readonly CompiledExpression _parseJson = Compile($"parse-json('{Numbers}')");
    private readonly CompiledExpression _xmlToJson = Compile($"xml-to-json(json-to-xml('{Numbers}'))");
    private readonly XPathEvaluationContext _context = new();

    /// <summary>Format a date and time with a picture of eight markers.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int FormatDateTime() => Run(_dateTime);

    /// <summary>Format an integer with a grouping picture.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int FormatInteger() => Run(_integer);

    /// <summary>Format an integer as an ordinal word.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int FormatIntegerWords() => Run(_integerWords);

    /// <summary>Format a decimal with a grouping picture.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int FormatNumber() => Run(_number);

    /// <summary>Parse a JSON array of eight numbers.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int ParseJsonNumbers() => Run(_parseJson);

    /// <summary>Convert the XML form of a JSON array of eight numbers back to JSON.</summary>
    /// <returns>The number of result items.</returns>
    [Benchmark(OperationsPerInvoke = Calls)]
    public int XmlToJsonNumbers() => Run(_xmlToJson);

    /// <summary>Releases the evaluation context.</summary>
    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    private static CompiledExpression Compile(string expression)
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
            ? compiled
            : throw new InvalidOperationException($"The expression does not compile: {diagnostic.Code}");
    }

    private int Run(CompiledExpression expression)
    {
        var count = 0;
        for (var i = 0; i < Calls; i++)
        {
            count += expression.Evaluate(_context).Count;
        }

        return count;
    }
}
