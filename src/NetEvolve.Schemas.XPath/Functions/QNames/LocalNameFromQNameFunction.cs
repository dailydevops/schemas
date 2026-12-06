namespace NetEvolve.Schemas.XPath.Functions.QNames;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:local-name-from-QName</c>: the local name of a QName as <c>xs:NCName</c>.</summary>
internal sealed class LocalNameFromQNameFunction : QNamePartFunction
{
    /// <summary>Initializes a new instance of the <see cref="LocalNameFromQNameFunction"/> class.</summary>
    /// <param name="versions">The language versions the instance serves.</param>
    public LocalNameFromQNameFunction(XPathVersionMask versions)
        : base("local-name-from-QName", versions) { }

    /// <inheritdoc />
    protected override XdmSequence Part(XdmQName qname) =>
        XdmSequence.Create(PrefixFromQNameFunction.NCNameItem(qname.Name.LocalName));
}
