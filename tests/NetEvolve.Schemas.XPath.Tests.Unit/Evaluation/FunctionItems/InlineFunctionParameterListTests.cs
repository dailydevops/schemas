namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;
using static Functions.Maps.MapFixture;

/// <summary>The parameter list of an inline function is checked in linear time (#1860).</summary>
public class InlineFunctionParameterListTests
{
    [Test]
    public async Task ALongParameterList_CompilesInLinearTime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var parameters = string.Join(",", Enumerable.Range(1, 200_000).Select(i => "$a" + i));
        var expression = $"function-arity(function({parameters}){{ $a1 + $a200000 }})";

        var watch = Stopwatch.StartNew();
        var result = Run(expression);
        watch.Stop();

        await Assert.That(result).IsEqualTo("integer:200000");
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }

    [Test]
    public async Task ADuplicateInALongParameterList_IsXQST0039(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var parameters = string.Join(",", Enumerable.Range(1, 1_000).Select(i => "$a" + i));

        _ = TryCompile($"function({parameters}, $a500){{ 1 }}", out var diagnostic);

        await Assert.That(diagnostic.Code).IsEqualTo("XQST0039");
    }

    [Test]
    public async Task AParameter_ShadowsAnOuterVariable_AndTheOuterOneIsVisibleAgain(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("for $a in 1 return (function($a) { $a }(2), $a)")).IsEqualTo("integer:2, integer:1");
    }
}
