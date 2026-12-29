namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One <c>name = "value"</c> pair of a decimal format declaration.</summary>
internal readonly struct DecimalFormatProperty
{
    /// <summary>Initializes a new instance of the <see cref="DecimalFormatProperty"/> struct.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The decoded value.</param>
    /// <param name="span">The offset and length of the pair in the query text.</param>
    public DecimalFormatProperty(string name, string value, SourceSpan span)
    {
        Name = name;
        Value = value;
        Span = span;
    }

    /// <summary>Gets the property name.</summary>
    public string Name { get; }

    /// <summary>Gets the decoded value.</summary>
    public string Value { get; }

    /// <summary>Gets the offset and length of the pair in the query text.</summary>
    public SourceSpan Span { get; }
}
