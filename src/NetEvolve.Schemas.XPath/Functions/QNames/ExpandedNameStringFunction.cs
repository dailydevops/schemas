namespace NetEvolve.Schemas.XPath.Functions.QNames;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:expanded-QName($value as xs:QName?) as xs:string?</c> (Functions and Operators 4.0): the name written <c>Q{uri}local</c>,
/// without any escaping of the URI.
/// </summary>
internal sealed class ExpandedNameStringFunction : QNamePartFunction
{
    /// <summary>Initializes a new instance of the <see cref="ExpandedNameStringFunction"/> class.</summary>
    public ExpandedNameStringFunction()
        : base("expanded-QName", XPathVersionMask.V40) { }

    /// <inheritdoc />
    protected override XdmSequence Part(XdmQName qname) =>
        XdmSequence.Create(XdmItem.FromString($"Q{{{qname.Name.NamespaceName}}}{qname.Name.LocalName}"));
}
