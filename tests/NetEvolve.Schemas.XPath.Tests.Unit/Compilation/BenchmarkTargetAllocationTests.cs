#if NET10_0_OR_GREATER
namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// The expressions of the XPath 3 benchmarks stay within the allocation targets of <c>benchmarks/targets</c>. Only the .NET 10 and later
/// builds are checked: the targets are recorded there. The <c>map:put</c> case starts from the empty map instead of three entries,
/// because the hash seed of a map is random per process and a collision of the first hash bits adds a trie node.
/// </summary>
public class BenchmarkTargetAllocationTests
{
    [Test]
    [Arguments(
        "format-dateTime(xs:dateTime('2024-03-07T09:15:06.456'), '[FNn], [D1o] [MNn] [Y0001] at [H01]:[m01]:[s01].[f001] [Z01:01]')",
        1632
    )]
    [Arguments("format-number(1234567.891, '#,##0.00')", 560)]
    [Arguments("(function($x as xs:integer) as xs:integer { $x * 2 })(21)", 400)]
    [Arguments("(abs#1)(-21)", 168)]
    [Arguments("let $f := substring(?, 2) return $f('abcdef')", 584)]
    [Arguments("map:size(map:put(map{}, 'd', 4))", 240)]
    public async Task Evaluate_StaysWithinTheBenchmarkTarget(string expression, int target)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V31)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .Build();
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V31, out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out _
        );
        using var context = new XPathEvaluationContext();

        var bytes = AllocationAssert.Measure(() => compiled!.Evaluate(context), warmups: 200, repeats: 50);

        await Assert.That(bytes).IsLessThanOrEqualTo(target);
    }
}
#endif
