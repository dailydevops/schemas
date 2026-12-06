namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Runs an XSLT transformation for <c>fn:transform</c>; the host supplies it through <see cref="XPathHostSlots.Transform"/>.</summary>
/// <remarks>
/// The XPath package contains no XSLT processor, so the function hands the work to the provider. A provider loads a stylesheet only
/// through <see cref="XPathEvaluationContext.ResourceResolver"/>, which denies every resource until the host configures a resolver.
/// </remarks>
public interface IXPathTransformProvider
{
    /// <summary>Runs the transformation that the options describe.</summary>
    /// <param name="options">The option map of <c>fn:transform</c> as a sequence of exactly one map item.</param>
    /// <param name="context">The evaluation context of the call; it carries the resource resolver, the cancellation token, and the work budget.</param>
    /// <returns>The result map of <c>fn:transform</c> as a sequence of exactly one map item.</returns>
    /// <exception cref="XPathException">The options are invalid (FOXT0002) or the transformation failed (FOXT0003).</exception>
    XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context);
}
