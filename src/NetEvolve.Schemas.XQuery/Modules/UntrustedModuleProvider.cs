namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;

/// <summary>
/// The provider of an untrusted module (XPath 4.0): such a module may load further modules only when they are untrusted as well (the loader then takes their text from the <c>content</c> option only), so a trusted load is refused
/// whatever the options of the caller say (FODC0016), and all modules of a graph operate with one trust level.
/// </summary>
internal sealed class UntrustedModuleProvider : IXQueryModuleProvider
{
    private readonly IXQueryModuleProvider _loader;

    /// <summary>Initializes a new instance of the <see cref="UntrustedModuleProvider"/> class.</summary>
    /// <param name="loader">The loader that serves the loads that stay untrusted.</param>
    public UntrustedModuleProvider(IXQueryModuleProvider loader) => _loader = loader;

    /// <inheritdoc/>
    public XdmMap Load(XPathEvaluationContext context, in XQueryModuleLoad request) =>
        request.Trusted
            ? throw new XPathException(
                new XPathDiagnostic(
                    DynamicErrorCodes.NotTrusted,
                    XPathErrorKind.Function,
                    "A module that is not trusted may not load a trusted module.",
                    -1,
                    0
                )
            )
            : _loader.Load(context, in request);
}
