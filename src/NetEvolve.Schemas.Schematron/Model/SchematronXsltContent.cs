namespace NetEvolve.Schemas.Schematron.Model;

using NetEvolve.Schemas.XPath.Xdm.Nodes;

// Internal parser intermediate: an XSLT instruction in the content of a property, under an XSLT query binding (#855). It holds the source
// element, which the build compiles as an instruction of the XSLT registry; it is never part of the public model and never read at run time.
internal sealed class SchematronXsltContent : SchematronMessagePart
{
    internal SchematronXsltContent(DocumentLocation location, XPathNode element)
        : base(location) => Element = element;

    // The XSLT element in the tree of its module; used at build time only.
    internal XPathNode Element { get; }
}
