namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One call of <c>fn:load-xquery-module</c> with its options converted to the types that the specification gives them.</summary>
internal readonly struct XQueryModuleLoad
{
    /// <summary>Initializes a new instance of the <see cref="XQueryModuleLoad"/> struct.</summary>
    /// <param name="moduleUri">The target namespace of the modules; never empty.</param>
    /// <param name="minimumVersion">The <c>xquery-version</c> option, <see langword="null"/> when absent.</param>
    /// <param name="locationHints">The <c>location-hints</c> option, empty when absent.</param>
    /// <param name="contextItem">The <c>context-item</c> option, <see langword="null"/> when absent or empty.</param>
    /// <param name="variables">The <c>variables</c> option, a map from <c>xs:QName</c> to the value, empty when absent.</param>
    /// <param name="content">The <c>content</c> option (XPath 4.0), the text of the module; <see langword="null"/> when absent or empty.</param>
    /// <param name="trusted">
    /// The <c>trusted</c> option (XPath 4.0). <see langword="false"/> means that the loaded modules have no access to external resources: they import no
    /// module and load no further module. The levels below 4.0 have no such option and always pass <see langword="true"/>.
    /// </param>
    public XQueryModuleLoad(
        string moduleUri,
        XsdDecimal? minimumVersion,
        string[] locationHints,
        XdmItem? contextItem,
        XdmMap variables,
        string? content = null,
        bool trusted = true
    )
    {
        Content = content;
        Trusted = trusted;
        ModuleUri = moduleUri;
        MinimumVersion = minimumVersion;
        LocationHints = locationHints;
        ContextItem = contextItem;
        Variables = variables;
    }

    /// <summary>Gets the target namespace of the modules.</summary>
    public string ModuleUri { get; }

    /// <summary>Gets the lowest XQuery version that the processor must support, <see langword="null"/> for no request.</summary>
    public XsdDecimal? MinimumVersion { get; }

    /// <summary>Gets the location hints in the order they were given.</summary>
    public string[] LocationHints { get; }

    /// <summary>Gets the initial context item of the global variables, <see langword="null"/> for none.</summary>
    public XdmItem? ContextItem { get; }

    /// <summary>Gets the values of the external variables, keyed by <c>xs:QName</c>.</summary>
    public XdmMap Variables { get; }

    /// <summary>Gets the text of the module, <see langword="null"/> when the modules come from the resolver.</summary>
    public string? Content { get; }

    /// <summary>Gets a value indicating whether the loaded modules have the trust of the caller.</summary>
    public bool Trusted { get; }

    /// <summary>Gets a request without options.</summary>
    /// <param name="moduleUri">The target namespace of the modules.</param>
    /// <returns>The request.</returns>
    public static XQueryModuleLoad Of(string moduleUri) =>
        new(moduleUri, null, Array.Empty<string>(), null, XdmMap.Empty);
}
