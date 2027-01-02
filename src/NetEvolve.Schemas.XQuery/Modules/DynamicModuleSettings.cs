namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Prolog.Functions;

/// <summary>
/// What a compiled program keeps for <c>fn:load-xquery-module</c>: the resolver of the static context that compiled it, the limits of its module graph, and the
/// static context and lowerings that its library modules are compiled with. A program compiled without a resolver keeps none, so the function stays denied.
/// </summary>
internal sealed class DynamicModuleSettings
{
    /// <summary>Initializes a new instance of the <see cref="DynamicModuleSettings"/> class.</summary>
    /// <param name="resolver">The text based resolver of the static context.</param>
    /// <param name="options">The limits of a module graph.</param>
    /// <param name="host">The static context of the compile; the modules never see its variables.</param>
    /// <param name="registry">The lowerings of the language level.</param>
    public DynamicModuleSettings(
        Api.IXQueryModuleResolver resolver,
        XQueryModuleOptions options,
        XPathStaticContext host,
        LoweringRegistry registry
    )
    {
        Resolver = resolver;
        Options = options;
        Registry = registry;

        // A library module is compiled against the static context of the caller, but a variable of the caller is not part of what a module may see.
        var builder = host.ToBuilder();
        builder.Variables.Clear();
        builder.HostSlots.Clear();
        Host = builder.Build();

        // An untrusted module calls no function that the host added.
        UntrustedHost = builder.WithoutHostFunctions().Build();
    }

    /// <summary>Gets the text based resolver of the static context; it is the only way a module text is reached.</summary>
    public Api.IXQueryModuleResolver Resolver { get; }

    /// <summary>Gets the limits of a module graph: the import depth and the module count of the whole evaluation.</summary>
    public XQueryModuleOptions Options { get; }

    /// <summary>Gets the static context that the library modules start from.</summary>
    public XPathStaticContext Host { get; }

    /// <summary>Gets the static context that untrusted library modules start from: <see cref="Host"/> without the functions of the host.</summary>
    public XPathStaticContext UntrustedHost { get; }

    /// <summary>Gets the lowerings of the language level.</summary>
    public LoweringRegistry Registry { get; }
}
