namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Runs queries that load library modules at run time through the public API, over synthetic module text.</summary>
internal static class DynamicModuleFixture
{
    public const string Basic = "urn:synthetic:dyn:basic";
    public const string External = "urn:synthetic:dyn:external";

    public const string BasicModule =
        "module namespace b = 'urn:synthetic:dyn:basic';"
        + " declare variable $b:one := 1;"
        + " declare variable $b:two := $b:one + 1;"
        + " declare function b:add($x as xs:integer) as xs:integer { $x + $b:two };"
        + " declare function b:add($x as xs:integer, $y as xs:integer) as xs:integer { $x + $y };"
        + " declare function b:zero() { 0 };"
        + " declare function b:apply($f as function(*), $x as item()*) { $f($x) };";

    public const string ExternalModule =
        "module namespace e = 'urn:synthetic:dyn:external';"
        + " declare variable $e:v as xs:string external;"
        + " declare variable $e:w := $e:v || '!';"
        + " declare function e:shout() { $e:w };";

    /// <summary>Compiles at the 3.1 level with a resolver and runs the query; the value, or the code of the compile or of the run.</summary>
    public static (string Value, string Code) Run(
        string query,
        DynamicResolver? resolver,
        int maxModuleCount = 64,
        XQueryVersion version = XQueryVersion.V31,
        CancellationToken evaluationToken = default
    )
    {
        var builder = XQueryStaticContext.Default.ToBuilder().WithVersion(version).WithMaxModuleCount(maxModuleCount);
        if (resolver is not null)
        {
            _ = builder.WithModuleResolver(resolver);
        }

        var compiled = XQueryExpression.TryCompile(query, builder.Build(), CancellationToken.None);
        if (compiled.Expression is not { } expression)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        using var context = new XQueryEvaluationContext { CancellationToken = evaluationToken };
        var result = expression.TryEvaluate(context);
        return result.Status == XPathEvaluationStatus.Ok
            ? (Render(result.Value), string.Empty)
            : (string.Empty, result.Diagnostic.Code);
    }

    /// <summary>Serves synthetic module text by location hint, or by target namespace for a request without a hint, and records every request.</summary>
    public sealed class DynamicResolver : IXQueryModuleResolver
    {
        private readonly Dictionary<string, string> _byNamespace = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _byHint = new(StringComparer.Ordinal);

        public List<string> Requests { get; } = [];

        public DynamicResolver Add(string targetNamespace, string text, string? hint = null)
        {
            if (hint is null)
            {
                _byNamespace[targetNamespace] = text;
            }
            else
            {
                _byHint[hint] = text;
            }

            return this;
        }

        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? moduleSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add($"{targetNamespace}@{locationHint ?? "-"}");
            return locationHint is null
                ? _byNamespace.TryGetValue(targetNamespace, out moduleSource)
                : _byHint.TryGetValue(locationHint, out moduleSource);
        }
    }
}
