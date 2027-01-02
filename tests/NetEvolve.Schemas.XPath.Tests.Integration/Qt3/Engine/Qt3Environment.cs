namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>
/// The parts of a QT3 environment the engine uses. Limitation: <c>collation</c>, <c>function-library</c> and <c>context-item</c> are ignored, and
/// the <c>uri</c> of a source and of a resource is served by a resolver, against the static base URI when it is relative.
/// </summary>
/// <param name="Sources">The sources.</param>
/// <param name="Params">The parameters.</param>
/// <param name="Namespaces">The namespace bindings.</param>
/// <param name="Resources">The resources, the files the text functions read.</param>
/// <param name="Collections">The collections of source documents <c>fn:collection</c> serves.</param>
/// <param name="DecimalFormats">The decimal formats <c>fn:format-number</c> resolves by name.</param>
/// <param name="Schemas">The schemas the engine registers, in declaration order.</param>
/// <param name="StaticBaseUri">The static base URI; <see langword="null"/> when the environment gives none or <c>#UNDEFINED</c>.</param>
/// <param name="Modules">The library modules that <c>fn:load-xquery-module</c> may load.</param>
/// <param name="StaticBaseUriUndefined"><see langword="true"/> when the environment declares the static base URI as <c>#UNDEFINED</c>, which is not the same as giving none.</param>
/// <param name="StaticBaseUriAssumed"><see langword="true"/> when the environment declares no static base URI and <paramref name="StaticBaseUri"/> is the folder the reader assumes.</param>
internal sealed record Qt3Environment(
    IReadOnlyList<Qt3Source> Sources,
    IReadOnlyList<Qt3Param> Params,
    IReadOnlyList<Qt3Namespace> Namespaces,
    IReadOnlyList<Qt3Resource> Resources,
    IReadOnlyList<Qt3Collection> Collections,
    IReadOnlyList<Qt3DecimalFormat> DecimalFormats,
    IReadOnlyList<Qt3Schema> Schemas,
    string? StaticBaseUri,
    IReadOnlyList<Qt3Module>? Modules = null,
    bool StaticBaseUriUndefined = false,
    bool StaticBaseUriAssumed = false
)
{
    /// <summary>Gets the environment of a case without one: no context item, no variable, no binding.</summary>
    public static Qt3Environment Empty { get; } = new([], [], [], [], [], [], [], null);
}
