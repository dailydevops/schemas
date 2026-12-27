namespace NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>One parameter of a function that a call may name by a keyword argument (XPath 4.0).</summary>
/// <param name="Name">The name of the parameter; it matches the name of a keyword argument as written, so a name with a prefix never does.</param>
/// <param name="Required">Whether a call must supply the parameter; an optional one has a default value.</param>
internal readonly record struct KeywordParameter(string Name, bool Required);
