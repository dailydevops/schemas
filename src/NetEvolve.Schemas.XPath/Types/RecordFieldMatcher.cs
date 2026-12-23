namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One field of a simple record type of XPath 4.0, bound: the key a map must have and the type of its value.</summary>
internal sealed class RecordFieldMatcher
{
    /// <summary>Initializes a new instance of the <see cref="RecordFieldMatcher"/> class.</summary>
    /// <param name="name">The field name.</param>
    /// <param name="value">The type of the value; <see langword="null"/> when none is declared, which is <c>item()*</c>.</param>
    public RecordFieldMatcher(string name, SequenceTypeMatcher? value)
    {
        Key = XdmItem.FromString(name);
        Value = value;
    }

    /// <summary>Gets the key of the field, an <c>xs:string</c>.</summary>
    public XdmItem Key { get; }

    /// <summary>Gets the matcher of the value; <see langword="null"/> when every value matches.</summary>
    public SequenceTypeMatcher? Value { get; }
}
