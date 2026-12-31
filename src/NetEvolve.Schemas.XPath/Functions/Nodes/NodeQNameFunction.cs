namespace NetEvolve.Schemas.XPath.Functions.Nodes;

using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:node-name($arg as node()?) as xs:QName?</c> (Functions and Operators 1.0, 2.1): the expanded name of an element, an attribute,
/// or a processing instruction; the empty sequence for the empty sequence and for the other kinds of node.
/// </summary>
internal class NodeQNameFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="NodeQNameFunction"/> class.</summary>
    public NodeQNameFunction()
        : this(1, [XPathParameterType.XNode(Occurrence.ZeroOrOne)]) { }

    /// <summary>Initializes a new instance of the <see cref="NodeQNameFunction"/> class with one fixed arity.</summary>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    private protected NodeQNameFunction(int arity, XPathParameterType[] parameters)
        : base("node-name", arity, arity, parameters) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (
            TryGetNode(ref invocation, 0, out var node)
            && node.Kind
                is XdmNodeKind.Element
                    or XdmNodeKind.Attribute
                    or XdmNodeKind.ProcessingInstruction
                    or XdmNodeKind.Namespace
        )
        {
            var names = node.Tree!.Names;
            var name = node.Name();
            var local = node.Kind == XdmNodeKind.Namespace ? node.NamespacePrefix() : names.GetString(name.Local);
            if (node.Kind == XdmNodeKind.Namespace && local.Length == 0)
            {
                return XPathEvaluationStatus.Ok; // the default namespace node has no name
            }

            var ns = names.GetString(name.NamespaceUri);
            var prefix = names.GetString(name.Prefix);
            var qname = new XsdQName(ns.Length == 0 ? null : ns, local);
            invocation.Result = XdmSequence.Create(
                XdmItem.FromQName(new XdmQName(qname, prefix.Length == 0 ? null : prefix))
            );
        }

        return XPathEvaluationStatus.Ok;
    }
}
