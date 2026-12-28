namespace NetEvolve.Schemas.XPath.Functions.Binding;

using NetEvolve.Schemas.XPath.Api;

/// <summary>One parameter of a function that a call may name by a keyword argument (XPath 4.0).</summary>
internal readonly struct KeywordParameter
{
    /// <summary>Initializes a new instance of the <see cref="KeywordParameter"/> struct.</summary>
    /// <param name="name">The expanded name of the parameter; a keyword argument matches it by expanded name.</param>
    /// <param name="required">Whether a call must supply the parameter; an optional one has a default value.</param>
    internal KeywordParameter(XPathQName name, bool required)
    {
        Name = name;
        Required = required;
    }

    /// <summary>Gets the name of the parameter.</summary>
    internal XPathQName Name { get; }

    /// <summary>Gets a value indicating whether a call must supply the parameter.</summary>
    internal bool Required { get; }
}
