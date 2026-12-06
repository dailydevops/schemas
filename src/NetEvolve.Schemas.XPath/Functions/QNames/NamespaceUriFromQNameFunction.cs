namespace NetEvolve.Schemas.XPath.Functions.QNames;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:namespace-uri-from-QName</c>: the namespace name of a QName as <c>xs:anyURI</c>, zero-length for a name in no namespace.</summary>
internal sealed class NamespaceUriFromQNameFunction : QNamePartFunction
{
    /// <summary>Initializes a new instance of the <see cref="NamespaceUriFromQNameFunction"/> class.</summary>
    /// <param name="versions">The language versions the instance serves.</param>
    public NamespaceUriFromQNameFunction(XPathVersionMask versions)
        : base("namespace-uri-from-QName", versions) { }

    /// <inheritdoc />
    protected override XdmSequence Part(XdmQName qname) =>
        XdmSequence.Create(XdmItem.FromAnyUri(qname.Name.NamespaceName ?? string.Empty));
}
