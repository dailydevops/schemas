namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// A JNode that wraps an array or a map is replaced by its value when it is passed to a parameter of type <c>array(*)</c> or <c>map(*)</c>
/// (XPath 4.0, Coercion Rules; #3607).
/// </summary>
public class JNodeArrayArgumentTests
{
    private const string Input = "let $in := map { 'd': [ 1.01e0, 2 ], 'm': map { 'k': 1 } } return ";

    private static string Run(string query, XPathVersion version = XPathVersion.V40)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, version)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        try
        {
            return Delta3Harness.Show(compiled.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return "error:" + exception.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("array:index-of($in/d, false())", "")]
    [Arguments("array:index-of($in/d, 2)", "2")]
    [Arguments("array:size($in/d)", "2")]
    [Arguments("array:get($in/d, 2)", "2")]
    [Arguments("array:empty($in/d)", "false")]
    [Arguments("array:index-where($in/d, fn { . = 2 })", "2")]
    [Arguments("array:slice($in/d, 2) ! array:size(.)", "1")]
    [Arguments("array:append($in/d, 3) ! array:size(.)", "3")]
    [Arguments("map:size($in/m)", "1")]
    [Arguments("map:get($in/m, 'k')", "1")]
    [Arguments("(function($a as array(*)) { array:size($a) })($in/d)", "2")]
    [Arguments("(function($m as map(*)) { map:size($m) })($in/m)", "1")]
    public async Task Argument_AJNodeOverAnArrayOrMap_IsReplacedByItsValue(
        string call,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(Input + call)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("array:size($in/m)")]
    [Arguments("map:size($in/d)")]
    [Arguments("(function($a as array(*)) { 1 })($in/m)")]
    public async Task Argument_AJNodeOverAValueOfAnotherType_RaisesXPTY0004(
        string call,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(Input + call)).IsEqualTo("error:XPTY0004");
    }
}
