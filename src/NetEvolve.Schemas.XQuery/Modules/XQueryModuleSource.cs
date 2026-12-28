namespace NetEvolve.Schemas.XQuery.Modules;

/// <summary>The text of a library module that a resolver found.</summary>
internal sealed class XQueryModuleSource
{
    /// <summary>Initializes a new instance of the <see cref="XQueryModuleSource"/> class.</summary>
    /// <param name="location">The identity of the module: two requests that name the same location share one compiled module. It is the base URI of the module when it is an absolute URI.</param>
    /// <param name="text">The module text.</param>
    public XQueryModuleSource(string location, string text)
    {
        Location = location;
        Text = text;
    }

    /// <summary>Gets the identity of the module.</summary>
    public string Location { get; }

    /// <summary>Gets the module text.</summary>
    public string Text { get; }
}
