namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:transform($options as map(*)) as map(*)</c> (Functions and Operators 3.1, 16.6): runs an XSLT transformation. The package has no
/// XSLT processor, so the function checks that the argument is a map and hands it to the <see cref="Abstractions.IXPathTransformProvider"/>
/// of the host slot <see cref="Abstractions.XPathHostSlots.Transform"/>.
/// </summary>
/// <remarks>
/// A call without a provider is FOXT0001. A provider that returns anything but one map breaks its contract, which is FOXT0003.
/// </remarks>
internal sealed class TransformFunction : Delta3Function
{
    private readonly string? _staticBaseUri;

    /// <summary>Initializes a new instance of the <see cref="TransformFunction"/> class without a static base URI.</summary>
    public TransformFunction()
        : this(null) { }

    /// <summary>Initializes a new instance of the <see cref="TransformFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI that a relative <c>stylesheet-location</c> is resolved against, or <see langword="null"/>.</param>
    public TransformFunction(Uri? staticBaseUri)
        : base("transform", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne)]) =>
        _staticBaseUri = ResourceUris.BaseOf(staticBaseUri);

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The argument is no map (XPTY0004), no provider is registered (FOXT0001), or the provider failed (FOXT0002, FOXT0003).
    /// </exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var provider = invocation.Context.Host.Transform ?? throw TransformErrors.NoProcessor();
        if (!XdmMap.TryRead(in invocation.Arguments[0], out _))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var options = ResolveLocation(in invocation.Arguments[0], _staticBaseUri);
        var result = provider.Transform(in options, invocation.Context);
        if (!XdmMap.TryRead(in result, out _))
        {
            throw TransformErrors.Failed("The transform provider returned no map.");
        }

        invocation.Result = PostProcess(in invocation.Arguments[0], result, invocation.Context);
        return XPathEvaluationStatus.Ok;
    }

    // A relative stylesheet-location or stylesheet-base-uri is resolved against the static base URI of the call (F&O 3.1, 16.6).
    private static XdmSequence ResolveLocation(in XdmSequence options, string? baseUri)
    {
        if (baseUri is null || !XdmMap.TryRead(in options, out var request))
        {
            return options;
        }

        var changed = false;
        foreach (var name in new[] { "stylesheet-location", "stylesheet-base-uri" })
        {
            var key = XdmItem.FromString(name);
            if (
                request!.TryGet(key, out var location)
                && location.Count == 1
                && (location[0].TryGetAnyUri(out var text) || location[0].TryGetString(out text))
                && text is not null
                && ResourceUris.Resolve(text, baseUri, out var absolute) == ResourceUriStatus.Resolved
            )
            {
                request = request.Put(key, XdmSequence.Create(XdmItem.FromString(absolute!)));
                changed = true;
            }
        }

        return changed ? request!.ToSequence() : options;
    }

    // The option post-process (16.6): a function(xs:string, item()*) as item()* that is called for each entry of the result map, and its
    // result replaces the value of the entry.
    private static XdmSequence PostProcess(in XdmSequence options, XdmSequence result, XPathEvaluationContext context)
    {
        _ = XdmMap.TryRead(in options, out var request);
        if (!request!.TryGet(XdmItem.FromString("post-process"), out var option))
        {
            return result;
        }

        if (option.Count != 1 || !option[0].TryGetFunction(out var function) || function!.Arity != 2)
        {
            throw TransformErrors.InvalidOptions("The option 'post-process' must be a function with two arguments.");
        }

        _ = XdmMap.TryRead(in result, out var map);
        var processed = XdmMap.Empty;
        foreach (var entry in map!.Entries())
        {
            var value = FunctionInvoker.Call(
                function,
                context,
                [XdmSequence.Create(entry.Key), entry.Value],
                default(SourceSpan)
            );
            processed = processed.Put(entry.Key, value);
        }

        return processed.ToSequence();
    }
}
