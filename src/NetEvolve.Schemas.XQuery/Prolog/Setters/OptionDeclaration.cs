namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The declaration <c>declare option prefix:name "value";</c> (XQuery 1.0, section 4.16). It belongs to the second part of the prolog.</summary>
internal sealed class OptionDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="OptionDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="prefix">The prefix of the option name, the empty string when it has none.</param>
    /// <param name="localName">The local part of the option name.</param>
    /// <param name="value">The value of the option.</param>
    /// <param name="nameSpan">The offset and length of the option name in the query text.</param>
    public OptionDeclaration(SourceSpan location, string prefix, string localName, string value, SourceSpan nameSpan)
        : base(location)
    {
        Prefix = prefix;
        LocalName = localName;
        Value = value;
        NameSpan = nameSpan;
    }

    /// <summary>Gets the prefix of the option name, the empty string when it has none.</summary>
    public string Prefix { get; }

    /// <summary>Gets the local part of the option name.</summary>
    public string LocalName { get; }

    /// <summary>Gets the value of the option.</summary>
    public string Value { get; }

    /// <summary>Gets the offset and length of the option name in the query text.</summary>
    public SourceSpan NameSpan { get; }
}
