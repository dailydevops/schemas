namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Context;

/// <summary>What the prolog of a module sets: the static context of the body and the settings that the XPath context has no place for.</summary>
internal sealed class PrologResult
{
    /// <summary>Initializes a new instance of the <see cref="PrologResult"/> class.</summary>
    /// <param name="staticContext">The context of the caller with the namespaces, the base URI, and the default collation of the prolog applied.</param>
    /// <param name="settings">The settings.</param>
    public PrologResult(XPathStaticContext staticContext, PrologSettings settings)
    {
        StaticContext = staticContext;
        Settings = settings;
    }

    /// <summary>Gets the context of the caller with the namespaces, the base URI, and the default collation of the prolog applied.</summary>
    public XPathStaticContext StaticContext { get; }

    /// <summary>Gets the settings.</summary>
    public PrologSettings Settings { get; }
}
