namespace NetEvolve.Schemas.Benchmarks.Schematron.Core;

using System.Globalization;
using System.Text;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Schematron;

/// <summary>
/// Validation against hundreds of patterns that each select a different element name, on a large instance. Unlike the
/// rule sets of <see cref="ValidationBenchmarks"/>, whose rules all share one context, every rule here can match only the
/// elements of its own name, so the figure shows what the name-test prefilter of the single-pass dispatch saves over asking
/// every rule about every element. There is no <c>System.Xml</c> equivalent of the dispatch, so the first measured value is the
/// target. The time target is deliberately loose (above the slowest run measured on a loaded machine, 10.6 ms mean; quiet median about 5.6 ms) so it does not flake, and the allocation target is the strict gate. Fired rules per run are <c>PatternCount * InstancesPerName</c>.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class ManyPatternsLargeDocBenchmarks
#pragma warning restore CA1515
{
    private const int PatternCount = 300;
    private const int InstancesPerName = 10;

    private readonly byte[] _document = BuildDocument();
    private ISchematronValidator _validator = null!;

    /// <summary>Builds the validator and proves that every rule fires once per element of its name.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _validator = SchemaValidator.ForSchematron(BuildSchema()).Build();
        var counter = new FiredRuleCounter();
        var result = _validator.WithReportSink(counter).Validate(_document.AsSpan());
        if (!result.IsValid || counter.FiredRules != PatternCount * InstancesPerName)
        {
            throw new InvalidOperationException(
                $"The rule set did not fire as expected: {counter.FiredRules} fired rules, valid: {result.IsValid}."
            );
        }
    }

    /// <summary>Validates memory.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateMemory() => _validator.Validate(_document.AsSpan()).Issues.Count;

    private static byte[] BuildSchema()
    {
        var sb = new StringBuilder("<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\"><ns prefix=\"i\" uri=\"")
            .Append(SchematronBenchmarkInput.Namespace)
            .Append("\"/>");
        for (var i = 0; i < PatternCount; i++)
        {
            var n = i.ToString(CultureInfo.InvariantCulture);
            _ = sb.Append("<pattern id=\"p")
                .Append(n)
                .Append("\"><rule context=\"i:e")
                .Append(n)
                .Append("\"><assert test=\"number(i:v) &gt; -1\">The value is too low.</assert></rule></pattern>");
        }

        return Encoding.UTF8.GetBytes(sb.Append("</schema>").ToString());
    }

    private static byte[] BuildDocument()
    {
        var sb = new StringBuilder("<root xmlns=\"").Append(SchematronBenchmarkInput.Namespace).Append("\">\n");
        for (var k = 0; k < InstancesPerName; k++)
        {
            for (var i = 0; i < PatternCount; i++)
            {
                var n = i.ToString(CultureInfo.InvariantCulture);
                _ = sb.Append("<e").Append(n).Append("><v>1</v></e").Append(n).Append(">\n");
            }
        }

        return Encoding.UTF8.GetBytes(sb.Append("</root>\n").ToString());
    }
}
