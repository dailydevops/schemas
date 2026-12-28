namespace NetEvolve.Schemas.XQuery.Modules;

/// <summary>What an <c>import module</c> asks of the <see cref="IXQueryModuleResolver"/>.</summary>
internal readonly struct XQueryModuleRequest
{
    /// <summary>Initializes a new instance of the <see cref="XQueryModuleRequest"/> struct.</summary>
    /// <param name="targetNamespace">The target namespace of the import; never empty.</param>
    /// <param name="locationHint">The location hint as written, <see langword="null"/> when the import has none or the resolver is asked without one.</param>
    /// <param name="baseUri">The base URI of the importing module, <see langword="null"/> when it has none.</param>
    public XQueryModuleRequest(string targetNamespace, string? locationHint, string? baseUri)
    {
        TargetNamespace = targetNamespace;
        LocationHint = locationHint;
        BaseUri = baseUri;
    }

    /// <summary>Gets the target namespace of the import.</summary>
    public string TargetNamespace { get; }

    /// <summary>Gets the location hint as written, <see langword="null"/> for a request without one.</summary>
    public string? LocationHint { get; }

    /// <summary>Gets the base URI of the importing module, <see langword="null"/> when it has none.</summary>
    public string? BaseUri { get; }
}
