namespace NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>One parameter of a function that a call may name by a keyword argument (XPath 4.0).</summary>
internal readonly struct KeywordParameter
{
    /// <summary>Initializes a new instance of the <see cref="KeywordParameter"/> struct.</summary>
    /// <param name="name">The name of the parameter; it matches the name of a keyword argument as written, so a name with a prefix never does.</param>
    /// <param name="required">Whether a call must supply the parameter; an optional one has a default value.</param>
    internal KeywordParameter(string name, bool required)
    {
        Name = name;
        Required = required;
    }

    /// <summary>Gets the name of the parameter.</summary>
    internal string Name { get; }

    /// <summary>Gets a value indicating whether a call must supply the parameter.</summary>
    internal bool Required { get; }
}
