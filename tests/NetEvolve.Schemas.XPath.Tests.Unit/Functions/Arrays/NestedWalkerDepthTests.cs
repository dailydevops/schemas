namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>The walkers of nested arrays and maps honor the recursion depth limit instead of exhausting the stack (#1862).</summary>
public class NestedWalkerDepthTests
{
    private const string Nested = "array:fold-left(array:join((1 to 60) ! [.]), [], function($a, $m) { [$a] })";

    private static readonly XPathLimits Shallow = XPathLimits.Default.WithMaxRecursionDepth(20);

    [Test]
    [Arguments("array:flatten(" + Nested + ")")]
    [Arguments("map:find(" + Nested + ", 'k')")]
    [Arguments("fn:serialize(" + Nested + ", map { 'method': 'text' })")]
    [Arguments("fn:data(" + Nested + ")")]
    [Arguments("fn:string-join(" + Nested + ")")]
    public async Task Walking_ANestingBeyondTheLimit_RaisesTheDepthError(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(CodeUnder(expression, Shallow)).IsEqualTo("XP0003");
    }

    [Test]
    [Arguments("array:flatten([[1], [[2]]])", "integer:1, integer:2")]
    [Arguments("fn:data([[1], [[2]]])", "integer:1, integer:2")]
    public async Task Walking_ANestingWithinTheLimit_Succeeds(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    private static string CodeUnder(string expression, XPathLimits limits)
    {
        var compiled = TryCompile(expression, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext { Limits = limits };
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }
}
