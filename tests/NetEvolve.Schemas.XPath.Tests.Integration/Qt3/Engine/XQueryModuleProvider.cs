namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The XQuery processor behind <c>fn:load-xquery-module</c> for the runner: the call is handed to the XQuery package as the query
/// <c>fn:load-xquery-module($uri, $options)</c> at the 4.0 level, so that the options <c>content</c> and <c>trusted</c> reach it; it is compiled with the module resolver of the case, so the XQuery package applies its own checks, limits,
/// and errors. The loader of that evaluation lives as long as the evaluation, and the function items and values it returns are valid for the call
/// that asked for them.
/// </summary>
internal sealed class XQueryModuleProvider : IXQueryModuleProvider
{
    private const string Query =
        "declare variable $uri as xs:string external; "
        + "declare variable $version as xs:decimal? external; "
        + "declare variable $hints as xs:string* external; "
        + "declare variable $item as item()? external; "
        + "declare variable $variables as map(*) external; "
        + "declare variable $content as xs:string? external; "
        + "declare variable $trusted as xs:boolean external; "
        + "fn:load-xquery-module("
        + "$uri, "
        + "map:merge(("
        + "map { 'location-hints': $hints, 'variables': $variables, 'trusted': $trusted }, "
        + "if (exists($content)) then map { 'content': $content } else (), "
        + "if (exists($version)) then map { 'xquery-version': $version } else (), "
        + "if (exists($item)) then map { 'context-item': $item } else ()"
        + ")))";

    private readonly XQueryExpression _expression;

    /// <summary>Initializes a new instance of the <see cref="XQueryModuleProvider"/> class.</summary>
    /// <param name="resolver">The resolver of the case, the only source of module text.</param>
    public XQueryModuleProvider(IXQueryModuleResolver resolver)
    {
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V40)
            .WithModuleResolver(resolver)
            .Build();
        _expression = XQueryExpression.Compile(Query, statics);
    }

    /// <inheritdoc />
    public XdmMap Load(XPathEvaluationContext context, in XQueryModuleLoad request)
    {
        ArgumentNullException.ThrowIfNull(context);

        using var evaluation = new XQueryEvaluationContext();
        var variables = evaluation.Variables;
        variables.Set(Name("uri"), XdmItem.FromString(request.ModuleUri));
        variables.Set(
            Name("version"),
            request.MinimumVersion is { } version ? XdmSequence.Create(XdmItem.FromDecimal(version)) : XdmSequence.Empty
        );
        var hints = new XdmItem[request.LocationHints.Length];
        for (var i = 0; i < hints.Length; i++)
        {
            hints[i] = XdmItem.FromString(request.LocationHints[i]);
        }

        variables.Set(Name("hints"), XdmSequence.Create(hints));
        variables.Set(Name("item"), request.ContextItem is { } item ? XdmSequence.Create(item) : XdmSequence.Empty);
        variables.Set(Name("variables"), request.Variables.ToSequence());
        variables.Set(
            Name("content"),
            request.Content is { } content ? XdmSequence.Create(XdmItem.FromString(content)) : XdmSequence.Empty
        );
        variables.Set(Name("trusted"), XdmSequence.Create(XdmItem.FromBoolean(request.Trusted)));

        // The error of the XQuery package is the error of the call, with its code.
        var result = _expression.TryEvaluate(evaluation);
        if (result.Status != XPathEvaluationStatus.Ok)
        {
            throw new XPathException(result.Diagnostic);
        }

        var value = result.Value;
        return XdmMap.TryRead(in value, out var map) ? map! : XdmMap.Empty;
    }

    private static XPathQName Name(string localName) => new(string.Empty, localName);
}
