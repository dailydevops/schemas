namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Maps;

/// <summary>
/// The seam through which <c>fn:load-xquery-module</c> reaches an XQuery processor (Functions and Operators 3.1, 16.3.1). The XPath package has none of its
/// own: the XQuery package sets a provider on the evaluation context for the span of an evaluation, and a context without one denies the function with FOQM0006.
/// The function registry does not change: the stub of the function stays the one registration and only asks the provider.
/// </summary>
internal interface IXQueryModuleProvider
{
    /// <summary>Loads the library modules of a target namespace.</summary>
    /// <param name="context">The evaluation context of the call.</param>
    /// <param name="request">The module URI and the options of the call, after the checks of the function.</param>
    /// <returns>The result map with the entries <c>variables</c> and <c>functions</c>.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">
    /// No module is found (FOQM0002), a module has a static error (FOQM0003), a supplied value does not fit its declaration (FOQM0005), no processor supports the
    /// request (FOQM0006), a module raises a dynamic error, or a limit of the module graph is exceeded.
    /// </exception>
    XdmMap Load(XPathEvaluationContext context, in XQueryModuleLoad request);
}
