namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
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
/// <para>
/// XPath 4.0 (Functions and Operators 4.0) has its own instance: a string key of <c>stylesheet-params</c> is XPTY0004, and the document of
/// <c>source-location</c> is loaded like <c>fn:doc</c>, so only through the resource resolver of the host, and handed to the provider as
/// <c>initial-match-selection</c>.
/// </para>
/// <para>
/// A call without a provider is FOXT0001. A provider that returns anything but one map breaks its contract, which is FOXT0003.
/// </para>
/// </remarks>
internal sealed class TransformFunction : Delta3Function
{
    // The option names of the request map (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49).
    private static readonly HashSet<string> RecognizedOptions = new(StringComparer.Ordinal)
    {
        "base-output-uri",
        "cache",
        "delivery-format",
        "enable-assertions",
        "enable-messages",
        "enable-trace",
        "function-params",
        "global-context-item",
        "initial-function",
        "initial-match-selection",
        "initial-mode",
        "initial-template",
        "package-location",
        "package-name",
        "package-node",
        "package-text",
        "package-version",
        "post-process",
        "requested-properties",
        "serialization-params",
        "source-location",
        "source-node",
        "static-params",
        "stylesheet-base-uri",
        "stylesheet-location",
        "stylesheet-node",
        "stylesheet-params",
        "stylesheet-text",
        "template-params",
        "trusted",
        "tunnel-params",
        "vendor-options",
        "xslt-version",
    };

    private readonly StaticBase _staticBaseUri;

    /// <summary>Initializes a new instance of the <see cref="TransformFunction"/> class without a static base URI.</summary>
    public TransformFunction()
        : this(default(StaticBase)) { }

    /// <summary>Initializes a new instance of the <see cref="TransformFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI that a relative <c>stylesheet-location</c> is resolved against, or <see langword="null"/>.</param>
    /// <param name="version40">Whether the instance serves XPath 4.0; otherwise it serves XPath 3.0 and 3.1.</param>
    public TransformFunction(StaticBase staticBaseUri, bool version40 = false)
        : base("transform", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne)])
    {
        _staticBaseUri = staticBaseUri;
        IsVersion40 = version40;
    }

    /// <summary>Gets a value indicating whether the instance serves XPath 4.0.</summary>
    internal bool IsVersion40 { get; }

    /// <inheritdoc />
    public override XPathVersionMask Versions => IsVersion40 ? XPathVersionMask.V40 : base.Versions;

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

        var options = ResolveLocation(in invocation.Arguments[0], _staticBaseUri.Text);
        if (IsVersion40)
        {
            options = Apply40Rules(options, invocation.Context);
        }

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

    private XdmSequence Apply40Rules(XdmSequence options, XPathEvaluationContext context)
    {
        _ = XdmMap.TryRead(in options, out var request);
        foreach (var entry in request!.Entries())
        {
            if (IsUnrecognizedOption(entry.Key))
            {
                throw TransformErrors.WrongType("The option is not recognized by fn:transform.");
            }
        }

        if (
            request.TryGet(XdmItem.FromString("stylesheet-params"), out var parameters)
            && XdmMap.TryRead(in parameters, out var map)
        )
        {
            foreach (var entry in map!.Entries())
            {
                if (!entry.Key.TryGetQName(out _))
                {
                    throw TransformErrors.WrongType("The keys of 'stylesheet-params' must be of type xs:QName.");
                }
            }
        }

        var key = XdmItem.FromString("source-location");
        if (!request.TryGet(key, out var location))
        {
            return options;
        }

        var selection = XdmItem.FromString("initial-match-selection");
        if (
            location.Count != 1
            || !(location[0].TryGetAnyUri(out var uri) || location[0].TryGetString(out uri))
            || request.TryGet(selection, out _)
        )
        {
            throw TransformErrors.InvalidOptions(
                "The option 'source-location' must be one string and excludes 'initial-match-selection'."
            );
        }

        // fn:doc brings the deny-by-default resolver, the limits, and the resolution against the static base URI.
        var document = new DocFunction(false, version40: true, _staticBaseUri).Call(
            context,
            [XdmSequence.Create(XdmItem.FromString(uri!))]
        );
        return request.Remove(key).Put(selection, document).ToSequence();
    }

    // An option name without a namespace that is not in the list of the draft is an error. A name in a namespace (a QName with a namespace
    // URI, or an EQName string) is a vendor option and is ignored.
    private static bool IsUnrecognizedOption(XdmItem key)
    {
        if (key.TryGetQName(out var qname))
        {
            return string.IsNullOrEmpty(qname!.Name.NamespaceName) && !RecognizedOptions.Contains(qname.Name.LocalName);
        }

        return key.TryGetString(out var text)
            && text is not null
            && !text.StartsWith("Q{", StringComparison.Ordinal)
            && !RecognizedOptions.Contains(text);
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
