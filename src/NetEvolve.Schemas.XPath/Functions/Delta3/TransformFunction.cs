namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;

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
    /// <summary>Initializes a new instance of the <see cref="TransformFunction"/> class.</summary>
    public TransformFunction()
        : base("transform", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne)]) { }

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

        var result = provider.Transform(in invocation.Arguments[0], invocation.Context);
        if (!XdmMap.TryRead(in result, out _))
        {
            throw TransformErrors.Failed("The transform provider returned no map.");
        }

        invocation.Result = result;
        return XPathEvaluationStatus.Ok;
    }
}
