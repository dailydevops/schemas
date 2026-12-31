namespace NetEvolve.Schemas.XPath.Functions.Nodes;

using System;
using System.Globalization;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>generate-id</c> (XSLT 2.0, 16.6; Functions and Operators 3.0, 14.6): the one implementation for the XSLT 2.0 host and for
/// XPath 3.0 and later. The id is made of the key of the tree and the index of the node, so it is the same for the same node in
/// every evaluation, differs for every node of every tree, and consists of ASCII letters and digits that start with a letter, a valid NCName.
/// This class is the XPath 3.0 and 3.1 registration and, with <c>generic</c>, the XPath 4.0 registration, which also takes a JNode: its id starts with <c>j</c>, so it
/// differs from every id of an XNode; <see cref="Xslt20GenerateIdFunction"/> adds the XSLT 2.0 host.
/// </summary>
/// <remarks>Limitation: the id says nothing about the position of the node; two ids are compared for equality only.</remarks>
internal class GenerateIdFunction : NodeFunction
{
    private readonly bool _generic;

    /// <summary>Initializes a new instance of the <see cref="GenerateIdFunction"/> class.</summary>
    /// <param name="generic"><see langword="true"/> for the XPath 4.0 form, which takes XNodes and JNodes.</param>
    public GenerateIdFunction(bool generic = false)
        : base(
            "generate-id",
            0,
            1,
            [new XPathParameterType(generic ? XPathItemType.Item : XPathItemType.Node, Occurrence.ZeroOrOne)]
        ) => _generic = generic;

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _generic ? XPathVersionMask.V40 : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (_generic && TryGetJNode(ref invocation, 0, out var jnode))
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromString(jnode.Node.GenerateId()));
            return XPathEvaluationStatus.Ok;
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(
                TryGetNode(ref invocation, 0, out var node, generalized: true) ? IdOf(in node) : string.Empty
            )
        );
        return XPathEvaluationStatus.Ok;
    }

    private static string IdOf(in XPathNode node) =>
        string.Concat(
            "d",
            node.Tree!.TreeId.ToString(CultureInfo.InvariantCulture),
            "n",
            node.Node.Index.ToString(CultureInfo.InvariantCulture),
            // A namespace node of an element that shares the row, and the implicit xml node, differ from the nodes of the other elements.
            node.OwnerPart == 0
                ? string.Empty
                : (node.OwnerPart < 0 ? "x" : "o") + Math.Abs(node.OwnerPart).ToString(CultureInfo.InvariantCulture)
        );
}
