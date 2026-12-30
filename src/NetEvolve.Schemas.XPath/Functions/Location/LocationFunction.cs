namespace NetEvolve.Schemas.XPath.Functions.Location;

using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:location($node as xnode()? := .) as fn:location-record?</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): where an element
/// starts in its source. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// The draft leaves it implementation-defined whether a node has a location. Only elements of a document that was loaded with positions have one;
/// every other node gives the empty sequence. <c>system-id</c> is the document URI and <c>public-id</c> is always empty. Limitations: an element
/// included through XInclude reports the document URI of the including tree, while line and column refer to the included resource; an element from the
/// replacement text of an entity reports the position of the reference.
/// </remarks>
internal sealed class LocationFunction : NodeFunction
{
    private static readonly LabeledRecordType LocationRecord = Label();

    private static readonly XdmItem SystemIdKey = XdmItem.FromString("system-id");
    private static readonly XdmItem PublicIdKey = XdmItem.FromString("public-id");
    private static readonly XdmItem LineKey = XdmItem.FromString("line-number");
    private static readonly XdmItem ColumnKey = XdmItem.FromString("column-number");

    /// <summary>Initializes a new instance of the <see cref="LocationFunction"/> class.</summary>
    public LocationFunction()
        : base("location", 0, 1, [new XPathParameterType(XPathItemType.Node, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The context item is absent (XPDY0002), or the context item or the argument is not an XML node (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (!TryGetNode(ref invocation, 0, out var node))
        {
            return XPathEvaluationStatus.Ok;
        }

        // A JNode passes the node() check of the call but is no XNode.
        if (node.Tree is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (node.Kind != XdmNodeKind.Element || node.Tree is not XmlDocumentTree tree)
        {
            return XPathEvaluationStatus.Ok;
        }

        var position = tree.GetPosition(node.Node.Index);
        if (position.Line <= 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        var systemId = node.Node.DocumentUriString is { } uri
            ? XdmSequence.Create(XdmItem.FromAnyUri(uri))
            : XdmSequence.Empty;

        invocation.Result = XdmMap
            .Empty.Put(SystemIdKey, systemId)
            .Put(PublicIdKey, XdmSequence.Empty)
            .Put(LineKey, XdmSequence.Create(XdmItem.FromInteger(position.Line)))
            .Put(ColumnKey, XdmSequence.Create(XdmItem.FromInteger(position.Column)))
            .WithLabel(LocationRecord)
            .ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static LabeledRecordType Label() =>
        BuiltInRecordTypes.TryGet(
            new XPathQName("http://www.w3.org/2005/xpath-functions", "location-record"),
            out var type
        )
            ? type
            : throw new InvalidOperationException("The built-in record type fn:location-record is not defined.");
}
