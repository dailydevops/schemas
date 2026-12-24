namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>Compiles and runs an expression under a chosen language version through the production registry; the default is XPath 4.0.</summary>
internal static class HigherOrderFixture
{
    public static string Run(string expression, XPathVersion version = XPathVersion.V40)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic, version)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    public static string Code(string expression, XPathVersion version = XPathVersion.V40) =>
        MapFixture.Code(expression, version);
}
